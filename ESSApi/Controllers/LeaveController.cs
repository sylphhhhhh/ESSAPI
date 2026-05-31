using ESSApi.Data;
using ESSApi.Dtos;
using ESSApi.Models;
using ESSApi.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace ESSApi.Controllers
{
    [Authorize]
    [Route("api/[controller]")]
    [ApiController]
    public class LeaveController : ControllerBase
    {
        private readonly ApplicationDbContext _db;

        private static readonly TimeZoneInfo WibZone = TimeZoneInfo.FindSystemTimeZoneById("SE Asia Standard Time");

        public LeaveController(ApplicationDbContext db)
        {
            _db = db;

            var wibTime = DateTime.UtcNow.AddHours(7);
        }

        private DateTime GetNowWib()
        {
            var utcNow = DateTime.UtcNow;
            return TimeZoneInfo.ConvertTimeFromUtc(utcNow, WibZone);
        }

        private int GetCurrentUserId()
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

            if (!int.TryParse(userId, out var parsedUserId))
                throw new UnauthorizedAccessException("Token tidak memiliki user id yang valid.");

            return parsedUserId;
        }

        private bool IsAdmin()
        {
            return User.IsInRole("Admin");
        }

        [HttpGet]
        public async Task<ActionResult<IEnumerable<Leave>>> GetAll()
        {
            if (!IsAdmin())
                return Forbid();

            var list = await _db.Leaves
                .OrderByDescending(l => l.DateCreated)
                .ToListAsync();

            return Ok(list);
        }

        [HttpGet("mine")]
        public async Task<ActionResult<IEnumerable<Leave>>> GetMine()
        {
            var currentUserId = GetCurrentUserId();
            var user = await _db.Users.FindAsync(currentUserId);

            if (user == null || !user.IsActive)
                return Unauthorized("User tidak valid / tidak aktif.");

            var list = await _db.Leaves
                .Where(l => l.FullName == user.FullName)
                .OrderByDescending(l => l.LeaveDate)
                .ToListAsync();

            return Ok(list);
        }

        [HttpGet("{id}")]
        public async Task<ActionResult<Leave>> GetById(int id)
        {
            var currentUserId = GetCurrentUserId();
            var user = await _db.Users.FindAsync(currentUserId);

            if (user == null || !user.IsActive)
                return Unauthorized("User tidak valid / tidak aktif.");

            var leave = await _db.Leaves.FindAsync(id);

            if (leave == null)
                return NotFound();

            if (leave.FullName != user.FullName && !IsAdmin())
                return Forbid();

            return Ok(leave);
        }

        [HttpPost]
        public async Task<ActionResult<Leave>> Create([FromBody] CreateLeaveDto dto)
        {
            var currentUserId = GetCurrentUserId();
            var user = await _db.Users.FindAsync(currentUserId);

            if (user == null || !user.IsActive)
                return Unauthorized("User tidak valid / tidak aktif.");

            var leaveDate = dto.LeaveDate.Date;

            var existing = await _db.Leaves
                .FirstOrDefaultAsync(l =>
                    l.FullName == user.FullName &&
                    l.LeaveDate.Date == leaveDate &&
                    l.Status != 2);

            if (existing != null)
                return BadRequest("Request leave untuk tanggal ini sudah ada.");

            var leave = new Leave
            {
                LeaveDate = leaveDate,
                FullName = user.FullName,
                Status = 0,
                DateCreated = GetNowWib()
            };

            _db.Leaves.Add(leave);
            await _db.SaveChangesAsync();

            return CreatedAtAction(nameof(GetById), new { id = leave.Id }, leave);
        }

        [Authorize(Roles = "Admin")]
        [HttpPut("{id}/approve")]
        public async Task<ActionResult<Leave>> Approve(int id)
        {
            var approverId = GetCurrentUserId();
            var approver = await _db.Users.FindAsync(approverId);

            if (approver == null || !approver.IsActive)
                return Unauthorized("Approver tidak valid / tidak aktif.");

            var leave = await _db.Leaves.FindAsync(id);

            if (leave == null)
                return NotFound("Request leave tidak ditemukan.");

            if (leave.Status == 2)
                return BadRequest("Request leave sudah di-delete.");

            leave.Status = 1;
            leave.Approver = approver.FullName;
            leave.ApprovalDate = GetNowWib();

            await _db.SaveChangesAsync();

            return Ok(leave);
        }

        [HttpDelete("{id}")]
        public async Task<ActionResult<Leave>> Delete(int id)
        {
            var currentUserId = GetCurrentUserId();
            var user = await _db.Users.FindAsync(currentUserId);

            if (user == null || !user.IsActive)
                return Unauthorized("User tidak valid / tidak aktif.");

            var leave = await _db.Leaves.FindAsync(id);

            if (leave == null)
                return NotFound("Request leave tidak ditemukan.");

            if (leave.FullName != user.FullName && !IsAdmin())
                return Forbid();

            if (leave.Status == 2)
                return BadRequest("Request leave sudah di-delete.");

            if (leave.Status == 0)
                return BadRequest("Request leave yang masih pending tidak bisa di-delete.");

            leave.Status = 2;

            await _db.SaveChangesAsync();

            return Ok(leave);
        }
    }
}
