using System.ComponentModel.DataAnnotations;
using ValidationException = Reminders.Core.Exceptions.ValidationException;

namespace Reminders.Core.Validation;

internal static class RequestValidator
{
    public static void Validate(object request)
    {
        var validationResults = new List<ValidationResult>();
        if (!Validator.TryValidateObject(
            request,
            new ValidationContext(request),
            validationResults,
            validateAllProperties: true))
        {
            var errorMessages = validationResults.Select(result => result.ErrorMessage);
            throw new ValidationException(string.Join(" ", errorMessages));
        }
    }
}
