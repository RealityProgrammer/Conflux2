using Conflux.Domain;
using Conflux.Domain.Entities;

namespace Conflux.Application.Services;

public interface IAuthMailService {
    Task<Result> SendConfirmationEmail(string userEmail, string token);
    Task<Result> SendPasswordResetEmail(string userEmail, string token);
}