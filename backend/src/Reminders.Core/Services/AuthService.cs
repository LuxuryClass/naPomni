using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Reminders.Core.Database;
using Reminders.Core.Dtos;
using Reminders.Core.Exceptions;
using Reminders.Core.Models;
using Reminders.Core.Repositories;
using Reminders.Core.Security;
using ValidationException = Reminders.Core.Exceptions.ValidationException;

namespace Reminders.Core.Services;

public class AuthService
{
    private const string UsersEmailIndexName = "ix_users_email";
    private const string EmailAlreadyRegisteredMessage = "Этот email уже зарегистрирован.";

    private readonly IUserRepository userRepository;
    private readonly IUnitOfWork unitOfWork;
    private readonly PasswordHasher passwordHasher;
    private readonly TimeProvider timeProvider;

    public AuthService(
        IUserRepository userRepository,
        IUnitOfWork unitOfWork,
        PasswordHasher passwordHasher,
        TimeProvider timeProvider)
    {
        this.userRepository = userRepository;
        this.unitOfWork = unitOfWork;
        this.passwordHasher = passwordHasher;
        this.timeProvider = timeProvider;
    }

    public async Task<UserResponse> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.Email?.Any(char.IsControl) ?? false)
        {
            throw new ValidationException("Email не должен содержать управляющие символы.");
        }

        var normalizedRequest = new RegisterRequest
        {
            Email = request.Email
                ?.Trim()
                .ToLowerInvariant() ?? string.Empty,
            Password = request.Password
        };

        var validationResults = new List<ValidationResult>();
        if (!Validator.TryValidateObject(
            normalizedRequest,
            new ValidationContext(normalizedRequest),
            validationResults,
            validateAllProperties: true))
        {
            var errorMessages = validationResults.Select(result => result.ErrorMessage);
            throw new ValidationException(string.Join(" ", errorMessages));
        }

        if (await userRepository.FindByEmailAsync(normalizedRequest.Email, cancellationToken) is not null)
        {
            throw CreateEmailConflict();
        }

        var user = new User
        {
            Id = Guid.NewGuid(),
            Email = normalizedRequest.Email,
            CreatedAt = timeProvider.GetUtcNow().UtcDateTime
        };
        user.PasswordHash = passwordHasher.HashPassword(user, normalizedRequest.Password);

        userRepository.Add(user);

        try
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch (Exception exception)
        {
            var updateException = exception as DbUpdateException;
            var isRegistrationUpdateFailure = updateException?.Entries.Count == 1
                && ReferenceEquals(updateException.Entries[0].Entity, user);
            userRepository.DiscardPendingAdd(user);

            if (!isRegistrationUpdateFailure
                || updateException?.InnerException is not PostgresException { TableName: "users" } postgresException)
                throw;

            switch (postgresException.SqlState)
            {
                case PostgresErrorCodes.UniqueViolation when
                    postgresException.ConstraintName == UsersEmailIndexName:
                    throw CreateEmailConflict(exception);
                case PostgresErrorCodes.CheckViolation when
                    postgresException.ConstraintName == "ck_users_email_normalized":
                    throw new ValidationException("Email содержит символы, которые не удалось привести к нижнему регистру.");
                default:
                    throw;
            }
        }

        return new UserResponse { Id = user.Id, Email = user.Email };
    }

    private static ConflictException CreateEmailConflict(Exception? innerException = null)
    {
        return new ConflictException(ErrorCodes.EmailAlreadyRegistered, EmailAlreadyRegisteredMessage, innerException);
    }
}
