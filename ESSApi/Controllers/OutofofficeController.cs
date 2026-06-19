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

        [HttpGet("pending-approval")]
        public async Task<ActionResult<IEnumerable<Outofoffice>>> GetPendingApproval()
        {
            var currentUserId = GetCurrentUserId();
            var approver = await _db.Users.FindAsync(currentUserId);

            if (approver == null || !approver.IsActive)
                return Unauthorized("Approver tidak valid / tidak aktif.");

            var query = _db.Outofoffices
                .Where(o => o.Status == 0 && o.Approver != null);

            var list = await query
                .OrderByDescending(o => o.DateCreated)
                .ToListAsync();

            list = list
                .Where(o => IsApproverInList(o.Approver, approver.FullName))
                .ToList();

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

            if (outofoffice.FullName != user.FullName &&
                !IsAdmin() &&
                !IsApproverInList(outofoffice.Approver, user.FullName))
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
                Approver = await BuildApproverListAsync(user.FullName),
                DateCreated = GetNowWib()
            };

            _db.Outofoffices.Add(outofoffice);
            await _db.SaveChangesAsync();

            await AddNotificationAsync(
                user.Id,
                "outoffice",
                "Pengajuan Out of Office Dikirim",
                $"Pengajuan out of office kamu untuk {outofoffice.OutofofficeDate:dd MMM yyyy} sedang menunggu persetujuan.",
                "Outofoffice",
                outofoffice.Id);
            await AddApprovalNotificationsAsync(
                outofoffice.Approver,
                "Approval Out of Office Baru",
                $"{user.FullName} mengajukan out of office untuk {outofoffice.OutofofficeDate:dd MMM yyyy}.",
                "Outofoffice",
                outofoffice.Id);
            await _db.SaveChangesAsync();

            return CreatedAtAction(nameof(GetById), new { id = outofoffice.Id }, outofoffice);
        }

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

            if (outofoffice.Status != 0)
                return BadRequest("Request out of office sudah diproses.");

            if (!IsApproverInList(outofoffice.Approver, approver.FullName))
                return Forbid();

            outofoffice.Status = 1;
            outofoffice.ApprovedBy = approver.FullName;
            outofoffice.ApproverDate = GetNowWib();

            var requester = await _db.Users.FirstOrDefaultAsync(u => u.FullName == outofoffice.FullName && u.IsActive);
            if (requester != null)
            {
                await AddNotificationAsync(
                    requester.Id,
                    "outoffice",
                    "Out of Office Disetujui",
                    $"Pengajuan out of office kamu pada {outofoffice.OutofofficeDate:dd MMM yyyy} disetujui oleh {approver.FullName}.",
                    "Outofoffice",
                    outofoffice.Id);
            }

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
