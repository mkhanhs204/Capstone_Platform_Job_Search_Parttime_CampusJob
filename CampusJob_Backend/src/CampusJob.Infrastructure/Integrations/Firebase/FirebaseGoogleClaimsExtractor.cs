using System.Collections;
using System.Text.Json;
using CampusJob.Application.Abstractions.Security;
using CampusJob.Application.Common.Exceptions;
using Newtonsoft.Json.Linq;

namespace CampusJob.Infrastructure.Integrations.Firebase;

/// <summary>
/// Extracts a verified <see cref="GoogleIdentity"/> from Firebase ID token claims,
/// using Google's canonical numeric subject (<c>firebase.identities["google.com"][0]</c>)
/// so Mobile Firebase Google Sign-In maps 1:1 to existing Web Google Sign-In accounts.
/// </summary>
public static class FirebaseGoogleClaimsExtractor
{
    public static GoogleIdentity ExtractGoogleIdentity(IReadOnlyDictionary<string, object> claims)
    {
        ArgumentNullException.ThrowIfNull(claims);

        var email = GetString(claims, "email");
        var emailVerified = GetBool(claims, "email_verified");
        var fullName = GetString(claims, "name");
        var picture = GetString(claims, "picture");
        var hostedDomain = GetString(claims, "hd");

        if (string.IsNullOrWhiteSpace(email) || !emailVerified)
            throw new AppException(ErrorCode.GoogleTokenInvalid);

        if (!claims.TryGetValue("firebase", out var firebaseObj) || firebaseObj is null)
            throw new AppException(ErrorCode.GoogleTokenInvalid);

        var signInProvider = GetNestedString(firebaseObj, "sign_in_provider");
        if (!string.Equals(signInProvider, "google.com", StringComparison.OrdinalIgnoreCase))
            throw new AppException(ErrorCode.GoogleTokenInvalid);

        var googleSubject = ExtractGoogleSubjectFromIdentities(firebaseObj);
        if (string.IsNullOrWhiteSpace(googleSubject))
            throw new AppException(ErrorCode.GoogleTokenInvalid);

        return new GoogleIdentity(
            Subject: googleSubject.Trim(),
            Email: email.Trim(),
            EmailVerified: true,
            HostedDomain: string.IsNullOrWhiteSpace(hostedDomain) ? null : hostedDomain.Trim(),
            FullName: string.IsNullOrWhiteSpace(fullName) ? null : fullName.Trim(),
            AvatarUrl: string.IsNullOrWhiteSpace(picture) ? null : picture.Trim(),
            Nonce: null);
    }

    private static string? ExtractGoogleSubjectFromIdentities(object firebaseObj)
    {
        var identitiesObj = GetNestedObject(firebaseObj, "identities");
        if (identitiesObj is null)
            return null;

        var googleIdsObj = GetNestedObject(identitiesObj, "google.com");
        if (googleIdsObj is null)
            return null;

        if (googleIdsObj is string singleStr)
            return string.IsNullOrWhiteSpace(singleStr) ? null : singleStr;

        if (googleIdsObj is JsonElement je)
        {
            if (je.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in je.EnumerateArray())
                {
                    var val = item.ValueKind == JsonValueKind.String ? item.GetString() : item.ToString();
                    if (!string.IsNullOrWhiteSpace(val))
                        return val;
                }
            }
            else if (je.ValueKind == JsonValueKind.String)
            {
                return je.GetString();
            }
            return null;
        }

        if (googleIdsObj is JArray jArray)
        {
            foreach (var item in jArray)
            {
                var val = item?.ToString();
                if (!string.IsNullOrWhiteSpace(val))
                    return val;
            }
            return null;
        }

        if (googleIdsObj is IEnumerable enumerable)
        {
            foreach (var item in enumerable)
            {
                var val = item?.ToString();
                if (!string.IsNullOrWhiteSpace(val))
                    return val;
            }
        }

        return null;
    }

    private static object? GetNestedObject(object container, string key)
    {
        if (container is IReadOnlyDictionary<string, object> roDict)
            return roDict.TryGetValue(key, out var val) ? val : null;

        if (container is IDictionary<string, object> dict)
            return dict.TryGetValue(key, out var val) ? val : null;

        if (container is IDictionary nonGenericDict)
            return nonGenericDict.Contains(key) ? nonGenericDict[key] : null;

        if (container is JObject jObj)
            return jObj.TryGetValue(key, StringComparison.OrdinalIgnoreCase, out var token) ? token : null;

        if (container is JsonElement je && je.ValueKind == JsonValueKind.Object)
            return je.TryGetProperty(key, out var prop) ? prop : null;

        return null;
    }

    private static string? GetNestedString(object container, string key)
    {
        var val = GetNestedObject(container, key);
        return ConvertToString(val);
    }

    private static string? GetString(IReadOnlyDictionary<string, object> claims, string key)
        => claims.TryGetValue(key, out var val) ? ConvertToString(val) : null;

    private static bool GetBool(IReadOnlyDictionary<string, object> claims, string key)
    {
        if (!claims.TryGetValue(key, out var val) || val is null)
            return false;

        return val switch
        {
            bool b => b,
            JValue jv when jv.Type == JTokenType.Boolean => jv.Value<bool>(),
            JsonElement je when je.ValueKind is JsonValueKind.True or JsonValueKind.False => je.GetBoolean(),
            string s => bool.TryParse(s, out var parsed) && parsed,
            _ => false
        };
    }

    private static string? ConvertToString(object? val) => val switch
    {
        null => null,
        string s => s,
        JValue jv => jv.Value?.ToString(),
        JsonElement je when je.ValueKind == JsonValueKind.String => je.GetString(),
        JsonElement je when je.ValueKind == JsonValueKind.Null => null,
        JsonElement je => je.ToString(),
        _ => val.ToString()
    };
}
