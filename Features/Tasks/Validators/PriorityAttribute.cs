using TaskManagementApi.Features.Tasks.Models;

namespace TaskManagementApi.Features.Tasks.Validators;

public class PriorityAttribute : ValidationAttribute
{
    //check if the value is a valid TaskPriority enum value
    protected override ValidationResult? IsValid(object? value, ValidationContext validationContext)
    {
        // Null values are allowed; use [Required] on the property if the value is mandatory
        if (value is null)
        {
            return ValidationResult.Success;
        }
        if (value is TaskPriority priority)
        {
            if (Enum.IsDefined(typeof(TaskPriority), priority))
            {
                return ValidationResult.Success;
            }
            else
            {
                var memberName = validationContext.MemberName ?? string.Empty;
                var message = string.IsNullOrWhiteSpace(ErrorMessage)
                    ? "The priority value is not valid." // fallback message
                    : ErrorMessage;
                return new ValidationResult(message, new[] { memberName });
            }
        }
        // If value is not a TaskPriority, treat as invalid usage of the attribute
        return new ValidationResult("Invalid data type for PriorityAttribute.");
    }
}
