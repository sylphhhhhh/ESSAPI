using ESSApi.Models;

namespace ESSApi.Dtos
{
    public class LoginDtos
    {
        public string Email { get; set; } = null!;
        public string Password { get; set; } = null!;
    }

    public class RefreshTokenDto
    {
        public string RefreshToken { get; set; } = null!;
    }
}
