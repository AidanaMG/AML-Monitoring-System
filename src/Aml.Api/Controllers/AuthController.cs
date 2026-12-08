using Aml.Api.Services;
using Aml.Domain.Entities;
using Aml.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Aml.Api.Dtos;

namespace Aml.Api.Controllers
{
    [ApiController]
    [Route("api/auth")]
    public class AuthController : ControllerBase
    {
        private readonly AmlDbContext _db;
        private readonly JwtTokenService _tokenService;
        private readonly ILogger<AuthController> _logger;

        public AuthController(AmlDbContext db, JwtTokenService tokenService, ILogger<AuthController> logger) 
        {
            _db = db;
            _tokenService = tokenService;
            _logger = logger;
        }


        [HttpPost("login")]
        public async Task<IActionResult> Login([FromBody] LoginRequest request, CancellationToken ct)
        {
            var user = await _db.Users.AsNoTracking()
                .FirstOrDefaultAsync(u => u.UserName == request.UserName, ct);


            if(user is null)
            {
                _logger.LogWarning("Login failed: user not found | IP: {Ip}", HttpContext.Connection.RemoteIpAddress);
                return Unauthorized("Invalid credentials");
            }

            if(!user.IsActive)
            {
                _logger.LogWarning("Login failed for {UserName}: user is inactive | IP: {Ip}", user.UserName, HttpContext.Connection.RemoteIpAddress);
                return Unauthorized("Invalid credentials");
            }

            var hasher = new PasswordHasher<User>();
            var result = hasher.VerifyHashedPassword(user, user.PasswordHash, request.Password);

            if(result == PasswordVerificationResult.Failed)
            {
                _logger.LogWarning("Login failed for {UserName}: invalid password | IP: {Ip}", user.UserName, HttpContext.Connection.RemoteIpAddress);
                return Unauthorized("Invalid credentials");
            }

            var token = _tokenService.CreateToken(user);

            _logger.LogInformation("Login successful for {UserName}", user.UserName);
            return Ok(new { token, userName = user.UserName, role = user.Role.ToString()});
        }
    }
}