using System.Text.Json;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Notifications.Commands.CompleteNotificationOutbox;

public enum NotificationDeliveryChannel { Realtime, Email, Push }
public sealed record RecordNotificationChannelDeliveryCommand(long OutboxId, string ClaimToken, NotificationDeliveryChannel Channel,
    IReadOnlyList<long>? PartialPushDeviceIds = null);

public sealed class RecordNotificationChannelDeliveryHandler(INotificationOutboxRepository repository, IUnitOfWork unit, IClock clock)
{
    public async Task<bool> HandleAsync(RecordNotificationChannelDeliveryCommand command, CancellationToken token = default)
    {
        if (!Enum.IsDefined(command.Channel)) throw new ArgumentOutOfRangeException(nameof(command.Channel));
        await unit.BeginReadCommittedTransactionAsync(token);
        try
        {
            var row = await repository.GetForUpdateAsync(command.OutboxId, false, token);
            var now = clock.UtcNow;
            if (row is null || row.DeliveryStatus != NotificationOutboxDeliveryStatus.Processing || row.ClaimToken != command.ClaimToken || row.ClaimedUntilUtc is null || row.ClaimedUntilUtc <= now)
            { await unit.RollbackTransactionAsync(token); return false; }
            if (command.Channel == NotificationDeliveryChannel.Realtime) row.RealtimeDeliveredAtUtc ??= now;
            else if (command.Channel == NotificationDeliveryChannel.Email) row.EmailDeliveredAtUtc ??= now;
            else
            {
                var fields = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(row.Payload)!;
                if (command.PartialPushDeviceIds is { Count: > 0 } ids)
                {
                    fields[NotificationOutboxEvent.AcceptedDevices] = JsonSerializer.SerializeToElement(ids.Distinct());
                    row.Payload = JsonSerializer.Serialize(fields);
                }
                else
                {
                    if (fields.Remove(NotificationOutboxEvent.AcceptedDevices))
                        row.Payload = JsonSerializer.Serialize(fields);
                    row.PushDeliveredAtUtc ??= now;
                }
            }
            await unit.CommitTransactionAsync(token); return true;
        }
        catch { using var recovery = new CancellationTokenSource(TimeSpan.FromSeconds(10)); await unit.RollbackTransactionAsync(recovery.Token); throw; }
    }
}
