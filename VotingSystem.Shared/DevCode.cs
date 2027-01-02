using System.Net.Mail;
using System.Numerics;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace VotingSystem.Shared;

public static class DevCode
{
    public static ActionResult<Result<T>> ToActionResult<T>(this Result<T> response)
    {
        if (response.IsValidationError())
        {
            return new BadRequestObjectResult(response);
        }

        if (response.IsNotFound())
        {
            return new NotFoundObjectResult(response);
        }

        if (response.IsSystemError())
        {
            return new ObjectResult(response)
            {
                StatusCode = StatusCodes.Status500InternalServerError
            };
        }

        return new OkObjectResult(response);
    }

    public static int ChangeToInt(this string value)
    {
        var isParsed = int.TryParse(value, out int result);
        if (isParsed)
        {
            return result;
        }
        else
        {
            throw new ArgumentException("Invalid integer value.");
        }
    }

    public static bool CanChangeToInt(this string value)
    {
        return int.TryParse(value, out _);
    }

    public static bool IsValidRequiredString(this string? value, int maxLength)
    {
        return !string.IsNullOrWhiteSpace(value) &&
            value.Length <= maxLength;
    }

    public static bool IsValidOptionalString(this string? value, int maxLength)
    {
        return value == null ||
            value.Length <= maxLength;
    }

    public static bool IsPositive<T>(this T value)
        where T : INumber<T>
    {
        return value > T.Zero;
    }

    public static bool IsNonNegative<T>(this T value)
        where T : INumber<T>
    {
        return value >= T.Zero;
    }

    public static bool IsValidEmail(this string? value, int maxLength)
    {
        return !string.IsNullOrWhiteSpace(value) &&
            value.Length <= maxLength &&
            MailAddress.TryCreate(value, out var email) &&
            string.Equals(email.Address, value, StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsValidPermissionName(this string? value)
    {
        return value.IsValidRequiredString(100) &&
            Regex.IsMatch(value!, "^[A-Z][A-Za-z0-9]*\\.[A-Z][A-Za-z0-9]*$");
    }

    public static Enums.EventStatus? ToEventStatus(this string? status)
    {
        return ParseExactEnum<Enums.EventStatus>(status);
    }

    public static bool IsValidEventStatus(this Enums.EventStatus? status)
    {
        return status.HasValue &&
            Enum.IsDefined(status.Value);
    }

    public static Enums.ResultStatus? ToResultStatus(this string? status)
    {
        return ParseExactEnum<Enums.ResultStatus>(status);
    }

    public static bool IsValidResultStatus(this Enums.ResultStatus status)
    {
        return Enum.IsDefined(status);
    }

    public static bool IsValidEventDate(this DateTime eventEndAt, DateTime eventStartAt)
    {
        return eventEndAt > eventStartAt;
    }

    public static bool IsValidVotingDate(this DateTime votingEndAt, DateTime votingStartAt)
    {
        return votingEndAt > votingStartAt;
    }

    public static bool IsVotingInsideEvent(
        this DateTime votingStartAt,
        DateTime votingEndAt,
        DateTime eventStartAt,
        DateTime eventEndAt)
    {
        return votingStartAt >= eventStartAt &&
            votingEndAt <= eventEndAt;
    }

    public static bool IsValidResultShowDate(this DateTime? resultShowEndAt, DateTime? resultShowStartAt)
    {
        if (resultShowStartAt.HasValue != resultShowEndAt.HasValue)
        {
            return false;
        }

        return !resultShowStartAt.HasValue ||
            resultShowEndAt > resultShowStartAt;
    }

    public static bool IsHalfHourSlot(this DateTime value)
    {
        return (value.Minute == 0 || value.Minute == 30) &&
            value.Ticks % TimeSpan.TicksPerMinute == 0;
    }

    private static TEnum? ParseExactEnum<TEnum>(string? value)
        where TEnum : struct, Enum
    {
        var isParsed = Enum.TryParse<TEnum>(value, false, out var parsed);
        if (!isParsed)
        {
            return null;
        }

        if (!Enum.IsDefined(parsed))
        {
            return null;
        }

        var isExactMatch = string.Equals(parsed.ToString(), value, StringComparison.Ordinal);
        if (!isExactMatch)
        {
            return null;
        }

        return parsed;
    }
}
