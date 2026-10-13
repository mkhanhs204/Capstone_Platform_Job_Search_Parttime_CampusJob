namespace CampusJob.Domain.ValueObjects;

public record Money(decimal Amount, string Currency = "VND")
{
    public static Money Zero(string currency = "VND") => new(0, currency);
    
    public Money Add(Money other)
    {
        if (Currency != other.Currency)
            throw new InvalidOperationException("Cannot add amounts with different currencies.");
        return new Money(Amount + other.Amount, Currency);
    }
}
