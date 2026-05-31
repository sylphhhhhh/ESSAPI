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
    public class OutofofficeController : ControllerBase
    {
        private readonly ApplicationDbContext _db;

        private static readonly TimeZoneInfo WibZone = TimeZoneInfo.FindSystemTimeZoneById("SE Asia Standard Time");

        public OutofofficeController(ApplicationDbContext db)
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
        public async Task<ActionResult<IEnumerable<Outofoffice>>> GetAll()
        {
            if (!IsAdmin())
                return Forbid();

            var list = await _db.Outofoffices
                .OrderByDescending(o => o.DateCreated)
                .ToListAsync();

            return Ok(list);
        }

        [HttpGet("mine")]
        public async Task<ActionResult<IEnumerable<Outofoffice>>> GetMine()
        {
            var currentUserId = GetCurrentUserId();
            var user = await _db.Users.FindAsync(currentUserId);

            if (user == null || !user.IsActive)
                return Unauthorized("User tidak valid / tidak aktif.");

            var list = await _db.Outofoffices
                .Where(o => o.FullName == user.FullName)
                .OrderByDescending(o => o.OutofofficeDate)
                .ToListAsync();

            return Ok(list);
        }

        [HttpGet("{id}")]
        public async Task<ActionResult<Outofoffice>> GetById(int id)
        {
            var currentUserId = GetCurrentUserId();
            var user = await _db.Users.FindAsync(currentUserId);

            if (user == null || !user.IsActive)
                return Unauthorized("User tidak valid / tidak aktif.");

            var outofoffice = await _db.Outofoffices.FindAsync(id);

            if (outofoffice == null)
                return NotFound();

            if (outofoffice.FullName != user.FullName && !IsAdmin())
                return Forbid();

            return Ok(outofoffice);
        }

        [HttpPost]
        public async Task<ActionResult<Outofoffice>> Create([FromBody] CreateOutofofficeDto dto)
        {
            var currentUserId = GetCurrentUserId();
            var user = await _db.Users.FindAsync(currentUserId);

            if (user == null || !user.IsActive)
                return Unauthorized("User tidak valid / tidak aktif.");

            var requestDate = dto.OutofofficeDate.Date;

            var existing = await _db.Outofoffices
                .FirstOrDefaultAsync(o =>
                    o.FullName == user.FullName &&
                    o.OutofofficeDate.Date == requestDate &&
                    o.Status != 2);

            if (existing != null)
                return BadRequest("Request out of office untuk tanggal ini sudah ada.");

            var outofoffice = new Outofoffice
            {
                OutofofficeDate = requestDate,
                FullName = user.FullName,
                Status = 0,
                DateCreated = GetNowWib()
            };

            _db.Outofoffices.Add(outofoffice);
            await _db.SaveChangesAsync();

            return CreatedAtAction(nameof(GetById), new { id = outofoffice.Id }, outofoffice);
        }

        [Authorize(Roles = "Admin")]
        [HttpPut("{id}/approve")]
        public async Task<ActionResult<Outofoffice>> Approve(int id)
        {
            var approverId = GetCurrentUserId();
            var approver = await _db.Users.FindAsync(approverId);

            if (approver == null || !approver.IsActive)
                return Unauthorized("Approver tidak valid / tidak aktif.");

            var outofoffice = await _db.Outofoffices.FindAsync(id);

            if (outofoffice == null)
                return NotFound("Request out of office tidak ditemukan.");

            if (outofoffice.Status == 2)
                return BadRequest("Request out of office sudah di-delete.");

            outofoffice.Status = 1;
            outofoffice.Approver = approver.FullName;
            outofoffice.ApproverDate = GetNowWib();

            await _db.SaveChangesAsync();

            return Ok(outofoffice);
        }

        [HttpDelete("{id}")]
        public async Task<ActionResult<Outofoffice>> Delete(int id)
        {
            var currentUserId = GetCurrentUserId();
            var user = await _db.Users.FindAsync(currentUserId);

            if (user == null || !user.IsActive)
                return Unauthorized("User tidak valid / tidak aktif.");

            var outofoffice = await _db.Outofoffices.FindAsync(id);

            if (outofoffice == null)
                return NotFound("Request out of office tidak ditemukan.");

            if (outofoffice.FullName != user.FullName && !IsAdmin())
                return Forbid();

            if (outofoffice.Status == 2)
                return BadRequest("Request out of office sudah di-delete.");

            if (outofoffice.Status == 0)
                return BadRequest("Request out of office yang masih pending tidak bisa di-delete.");

            outofoffice.Status = 2;

            await _db.SaveChangesAsync();

            return Ok(outofoffice);
        }
    }
}
