using ESSApi.Data;
using ESSApi.Dtos;
using ESSApi.Models;
using ESSApi.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Cryptography;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Identity;

namespace ESSApi.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class LoginController : ControllerBase
    {

        private readonly ApplicationDbContext _db;

        private readonly IConfiguration _config;

        public LoginController(ApplicationDbContext db, IConfiguration config)
        {
            _db = db;
            _config = config;
        }

        private string GenerateJwtToken(User user)
        {
            var jwtKey = _config["Jwt:Key"]
                ?? throw new InvalidOperationException("Jwt:Key belum dikonfigurasi.");
            var jwtIssuer = _config["Jwt:Issuer"]
                ?? throw new InvalidOperationException("Jwt:Issuer belum dikonfigurasi.");
            var jwtAudience = _config["Jwt:Audience"]
                ?? throw new InvalidOperationException("Jwt:Audience belum dikonfigurasi.");

            var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey));
            var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

            var claims = new[]
            {
                new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
                new Claim(ClaimTypes.Email, user.Email),
                new Claim(ClaimTypes.Role, user.Role),
                new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
            };

            var token = new JwtSecurityToken(
                issuer: jwtIssuer,
                audience: jwtAudience,
                claims: claims,
                expires: DateTime.UtcNow.AddMinutes(15),
                signingCredentials: creds
            );

            return new JwtSecurityTokenHandler().WriteToken(token);
        }

        private static string GenerateRefreshTokenValue()
        {
            var randomBytes = RandomNumberGenerator.GetBytes(64);
            return Convert.ToBase64String(randomBytes);
        }

        private RefreshToken CreateRefreshToken(User user)
        {
            return new RefreshToken
            {
                UserId = user.Id,
                Token = GenerateRefreshTokenValue(),
                CreatedAt = DateTime.UtcNow,
                ExpiresAt = DateTime.UtcNow.AddDays(30)
            };
        }

        [Authorize]
        [HttpGet("me")]
        public IActionResult GetMe()
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

            if (userId == null) return Unauthorized("Token valid tapi klaim tidak ditemukan");

            return Ok(new
            {
                Message = "Token Valid!",
                YourId = userId
            });
        }

        [HttpPost("login")]
        public async Task<IActionResult> Login(LoginDtos model)
        {
            var user = await _db.Users
                .FirstOrDefaultAsync(x => x.Email == model.Email);

            if (user == null || !user.IsActive)
                return Unauthorized("Invalid credentials");

            var hasher = new PasswordHasher<User>();
            var result = hasher.VerifyHashedPassword(user, user.PasswordHash, model.Password);

            if (result != PasswordVerificationResult.Success)
                return Unauthorized("Invalid credentials");

            var token = GenerateJwtToken(user);
            var refreshToken = CreateRefreshToken(user);

            _db.RefreshTokens.Add(refreshToken);
            await _db.SaveChangesAsync();

            return Ok(new
            {
                accessToken = token,
                refreshToken = refreshToken.Token,
                refreshTokenExpiresAt = refreshToken.ExpiresAt,
                userId = user.Id,
                role = user.Role
            });
        }

        [HttpPost("refresh")]
        public async Task<IActionResult> Refresh(RefreshTokenDto model)
        {
            var savedToken = await _db.RefreshTokens
                .Include(t => t.User)
                .FirstOrDefaultAsync(t => t.Token == model.RefreshToken);

            if (savedToken == null ||
                savedToken.User == null ||
                !savedToken.User.IsActive ||
                savedToken.RevokedAt != null ||
                savedToken.ExpiresAt <= DateTime.UtcNow)
            {
                return Unauthorized("Refresh token tidak valid atau sudah expired.");
            }

            savedToken.RevokedAt = DateTime.UtcNow;

            var newAccessToken = GenerateJwtToken(savedToken.User);
            var newRefreshToken = CreateRefreshToken(savedToken.User);

            _db.RefreshTokens.Add(newRefreshToken);
            await _db.SaveChangesAsync();

            return Ok(new
            {
                accessToken = newAccessToken,
                refreshToken = newRefreshToken.Token,
                refreshTokenExpiresAt = newRefreshToken.ExpiresAt,
                userId = savedToken.User.Id,
                role = savedToken.User.Role
            });
        }
    }
}
