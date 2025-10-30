using System;
using System.ComponentModel.DataAnnotations;

namespace TaskManagementApi.Features.Tasks.Validators;

/// <summary>
/// Custom validation attribute to ensure date/time is not in the past
/// </summary>
public class FutureDateAttribute : ValidationAttribute
{
    protected override ValidationResult? IsValid(object? value, ValidationContext validationContext)
    {
        // Null values are allowed; use [Required] on the property if the value is mandatory
        if (value is null)
        {
            return ValidationResult.Success;
        }

        if (value is DateTime dateTime)
        {
            // Normalize to UTC for consistent comparison. If Kind is Unspecified, ToUniversalTime
            // will treat it as local; callers should provide an explicit Kind when possible.
            var providedDateUtc = dateTime.Kind == DateTimeKind.Utc ? dateTime : dateTime.ToUniversalTime();
            var nowUtc = DateTime.UtcNow;

            // Compare full DateTime (including time) so past times on the same day are rejected
            if (providedDateUtc < nowUtc)
            {
                // Build a ValidationResult that targets the member being validated
                var memberName = validationContext.MemberName ?? string.Empty;
                var message = string.IsNullOrWhiteSpace(ErrorMessage)
                    ? "The date/time must not be in the past." // fallback message
                    : ErrorMessage;

                return new ValidationResult(message, new[] { memberName });
            }

            return ValidationResult.Success;
        }

        // If value is not a DateTime, treat as invalid usage of the attribute
        return new ValidationResult("Invalid data type for FutureDateAttribute.");
    }
}
