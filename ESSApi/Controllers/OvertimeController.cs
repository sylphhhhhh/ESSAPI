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

        private async Task<string?> BuildApproverListAsync(string employeeName)
        {
            var approvers = await _db.Hierarchies
                .Where(h => h.Fullname == employeeName && h.Supervisor != null)
                .Select(h => h.Supervisor!)
                .Distinct()
                .ToListAsync();

            return approvers.Count == 0 ? null : string.Join(", ", approvers);
        }

        private static bool IsApproverInList(string? approverList, string approverName)
        {
            if (string.IsNullOrWhiteSpace(approverList))
                return false;

            return approverList
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Any(name => string.Equals(name, approverName, StringComparison.OrdinalIgnoreCase));
        }

        private async Task AddNotificationAsync(
            int userId,
            string type,
            string title,
            string message,
            string referenceType,
            int referenceId)
        {
            _db.Notifications.Add(new Notification
            {
                UserId = userId,
                Type = type,
                Title = title,
                Message = message,
                ReferenceType = referenceType,
                ReferenceId = referenceId,
                CreatedAt = GetNowWib()
            });

            await Task.CompletedTask;
        }

        private async Task AddApprovalNotificationsAsync(string? approverList, string title, string message, string referenceType, int referenceId)
        {
            if (string.IsNullOrWhiteSpace(approverList))
                return;

            var names = approverList
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .ToList();

            var approvers = await _db.Users
                .Where(u => u.IsActive && names.Contains(u.FullName))
                .ToListAsync();

            foreach (var approver in approvers)
            {
                await AddNotificationAsync(approver.Id, "approval", title, message, referenceType, referenceId);
            }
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

        [HttpGet("pending-approval")]
        public async Task<ActionResult<IEnumerable<Overtime>>> GetPendingApproval(int? month, int? year)
        {
            var currentUserId = GetCurrentUserId();
            var approver = await _db.Users.FindAsync(currentUserId);

            if (approver == null || !approver.IsActive)
                return Unauthorized("Approver tidak valid / tidak aktif.");

            var query = _db.Overtimes
                .Where(o => o.Status == 0 && o.Approver != null);

            if (month.HasValue)
                query = query.Where(o => o.Date.Month == month.Value);

            if (year.HasValue)
                query = query.Where(o => o.Date.Year == year.Value);

            var list = await query
                .OrderByDescending(o => o.Date)
                .ThenByDescending(o => o.StartTime)
                .ToListAsync();

            list = list
                .Where(o => IsApproverInList(o.Approver, approver.FullName))
                .ToList();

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

            if (overtime.Fullname != user.FullName &&
                !IsAdmin() &&
                !IsApproverInList(overtime.Approver, user.FullName))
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
                Approver = await BuildApproverListAsync(user.FullName),
                DateCreated = GetNowWib()
            };

            _db.Overtimes.Add(overtime);
            await _db.SaveChangesAsync();

            await AddNotificationAsync(
                user.Id,
                "overtime",
                "Pengajuan Overtime Dikirim",
                $"Pengajuan overtime kamu pada {overtime.Date:dd MMM yyyy} sedang menunggu persetujuan.",
                "Overtime",
                overtime.Id);
            await AddApprovalNotificationsAsync(
                overtime.Approver,
                "Approval Overtime Baru",
                $"{user.FullName} mengajukan overtime pada {overtime.Date:dd MMM yyyy}.",
                "Overtime",
                overtime.Id);
            await _db.SaveChangesAsync();

            return CreatedAtAction(nameof(GetById), new { id = overtime.Id }, overtime);
        }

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

            if (overtime.Status != 0)
                return BadRequest("Request overtime sudah diproses.");

            if (!IsApproverInList(overtime.Approver, approver.FullName))
                return Forbid();

            overtime.Status = 1;
            overtime.ApprovedBy = approver.FullName;
            overtime.ApprovalDate = GetNowWib();

            var requester = await _db.Users.FirstOrDefaultAsync(u => u.FullName == overtime.Fullname && u.IsActive);
            if (requester != null)
            {
                await AddNotificationAsync(
                    requester.Id,
                    "overtime",
                    "Overtime Disetujui",
                    $"Pengajuan overtime kamu pada {overtime.Date:dd MMM yyyy} disetujui oleh {approver.FullName}.",
                    "Overtime",
                    overtime.Id);
            }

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
