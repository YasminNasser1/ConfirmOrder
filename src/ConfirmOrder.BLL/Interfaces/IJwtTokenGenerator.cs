using ConfirmOrder.DAL.Entities;
using ConfirmOrder.Shared.DTOs.Auth;

namespace ConfirmOrder.BLL.Interfaces;

public interface IJwtTokenGenerator
{
    AuthResponse GenerateToken(User user);
}
