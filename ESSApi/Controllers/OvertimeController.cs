using ESSApi.Data;
using ESSApi.Dtos;
using ESSApi.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace ESSApi.Controllers
{
    [Authorize]
    [Route("api/[controller]")]
    [ApiController]
    public class OvertimeController : ControllerBase
    {
        private readonly ApplicationDbContext _db;

        private static readonly TimeZoneInfo WibZone = TimeZoneInfo.FindSystemTimeZoneById("SE Asia Standard Time");

        public OvertimeController(ApplicationDbContext db)
        {
            _db = db;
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
        public async Task<ActionResult<IEnumerable<Overtime>>> GetAll(int? month, int? year)
        {
            if (!IsAdmin())
                return Forbid();

            var query = _db.Overtimes.AsQueryable();

            if (month.HasValue)
                query = query.Where(o => o.Date.Month == month.Value);

            if (year.HasValue)
                query = query.Where(o => o.Date.Year == year.Value);

            var list = await query
                .OrderByDescending(o => o.Date)
                .ThenByDescending(o => o.DateCreated)
                .ToListAsync();

            return Ok(list);
        }

        [HttpGet("mine")]
        public async Task<ActionResult<IEnumerable<Overtime>>> GetMine(int? month, int? year)
        {
            var currentUserId = GetCurrentUserId();
            var user = await _db.Users.FindAsync(currentUserId);

            if (user == null || !user.IsActive)
                return Unauthorized("User tidak valid / tidak aktif.");

            var query = _db.Overtimes
                .Where(o => o.Fullname == user.FullName);

            if (month.HasValue)
                query = query.Where(o => o.Date.Month == month.Value);

            if (year.HasValue)
                query = query.Where(o => o.Date.Year == year.Value);

            var list = await query
                .OrderByDescending(o => o.Date)
                .ThenByDescending(o => o.StartTime)
                .ToListAsync();

            return Ok(list);
        }

        [HttpGet("{id}")]
        public async Task<ActionResult<Overtime>> GetById(int id)
        {
            var currentUserId = GetCurrentUserId();
            var user = await _db.Users.FindAsync(currentUserId);

            if (user == null || !user.IsActive)
                return Unauthorized("User tidak valid / tidak aktif.");

            var overtime = await _db.Overtimes.FindAsync(id);

            if (overtime == null)
                return NotFound("Request overtime tidak ditemukan.");

            if (overtime.Fullname != user.FullName && !IsAdmin())
                return Forbid();

            return Ok(overtime);
        }

        [HttpPost]
        public async Task<ActionResult<Overtime>> Create([FromBody] CreateOvertimeDto dto)
        {
            var currentUserId = GetCurrentUserId();
            var user = await _db.Users.FindAsync(currentUserId);

            if (user == null || !user.IsActive)
                return Unauthorized("User tidak valid / tidak aktif.");

            var overtimeDate = dto.Date.Date;

            if (dto.StartTime >= dto.EndTime)
                return BadRequest("Jam selesai overtime harus lebih besar dari jam mulai.");

            if (string.IsNullOrWhiteSpace(dto.Task))
                return BadRequest("Task overtime wajib diisi.");

            var hasOverlap = await _db.Overtimes
                .AnyAsync(o =>
                    o.Fullname == user.FullName &&
                    o.Date.Date == overtimeDate &&
                    o.Status != 2 &&
                    dto.StartTime < o.EndTime &&
                    dto.EndTime > o.StartTime);

            if (hasOverlap)
                return BadRequest("Request overtime pada jam tersebut sudah ada atau overlap.");

            var overtime = new Overtime
            {
                Date = overtimeDate,
                StartTime = dto.StartTime,
                EndTime = dto.EndTime,
                Task = dto.Task.Trim(),
                Fullname = user.FullName,
                Status = 0,
                DateCreated = GetNowWib()
            };

            _db.Overtimes.Add(overtime);
            await _db.SaveChangesAsync();

            return CreatedAtAction(nameof(GetById), new { id = overtime.Id }, overtime);
        }

        [Authorize(Roles = "Admin")]
        [HttpPut("{id}/approve")]
        public async Task<ActionResult<Overtime>> Approve(int id)
        {
            var approverId = GetCurrentUserId();
            var approver = await _db.Users.FindAsync(approverId);

            if (approver == null || !approver.IsActive)
                return Unauthorized("Approver tidak valid / tidak aktif.");

            var overtime = await _db.Overtimes.FindAsync(id);

            if (overtime == null)
                return NotFound("Request overtime tidak ditemukan.");

            if (overtime.Status == 2)
                return BadRequest("Request overtime sudah di-delete.");

            overtime.Status = 1;
            overtime.Approver = approver.FullName;
            overtime.ApprovalDate = GetNowWib();

            await _db.SaveChangesAsync();

            return Ok(overtime);
        }

        [HttpDelete("{id}")]
        public async Task<ActionResult<Overtime>> Delete(int id)
        {
            var currentUserId = GetCurrentUserId();
            var user = await _db.Users.FindAsync(currentUserId);

            if (user == null || !user.IsActive)
                return Unauthorized("User tidak valid / tidak aktif.");

            var overtime = await _db.Overtimes.FindAsync(id);

            if (overtime == null)
                return NotFound("Request overtime tidak ditemukan.");

            if (overtime.Fullname != user.FullName && !IsAdmin())
                return Forbid();

            if (overtime.Status == 2)
                return BadRequest("Request overtime sudah di-delete.");

            if (overtime.Status == 0)
                return BadRequest("Request overtime yang masih pending tidak bisa di-delete.");

            overtime.Status = 2;

            await _db.SaveChangesAsync();

            return Ok(overtime);
        }
    }
}
