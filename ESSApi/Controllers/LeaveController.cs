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

        private const int AnnualLeaveAllowance = 15;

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

        private async Task<int> GetUsedAnnualLeaveAsync(string fullName, int year)
        {
            return await _db.Leaves
                .CountAsync(l =>
                    l.FullName == fullName &&
                    l.LeaveDate.Year == year &&
                    l.Status != 2);
        }

        private static LeaveBalanceDto BuildLeaveBalance(int year, int used)
        {
            var remaining = Math.Max(0, AnnualLeaveAllowance - used);

            return new LeaveBalanceDto
            {
                Year = year,
                TotalAllowance = AnnualLeaveAllowance,
                Used = used,
                Remaining = remaining,
                CanRequest = remaining > 0,
                Message = remaining > 0 ? string.Empty : "Cuti sudah habis"
            };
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

        [HttpGet("balance")]
        public async Task<ActionResult<LeaveBalanceDto>> GetBalance(int? year)
        {
            var currentUserId = GetCurrentUserId();
            var user = await _db.Users.FindAsync(currentUserId);

            if (user == null || !user.IsActive)
                return Unauthorized("User tidak valid / tidak aktif.");

            var selectedYear = year ?? GetNowWib().Year;
            var used = await GetUsedAnnualLeaveAsync(user.FullName, selectedYear);

            return Ok(BuildLeaveBalance(selectedYear, used));
        }

        [HttpGet("pending-approval")]
        public async Task<ActionResult<IEnumerable<Leave>>> GetPendingApproval()
        {
            var currentUserId = GetCurrentUserId();
            var approver = await _db.Users.FindAsync(currentUserId);

            if (approver == null || !approver.IsActive)
                return Unauthorized("Approver tidak valid / tidak aktif.");

            var query = _db.Leaves
                .Where(l => l.Status == 0 && l.Approver != null);

            var list = await query
                .OrderByDescending(l => l.DateCreated)
                .ToListAsync();

            list = list
                .Where(l => IsApproverInList(l.Approver, approver.FullName))
                .ToList();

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

            if (leave.FullName != user.FullName &&
                !IsAdmin() &&
                !IsApproverInList(leave.Approver, user.FullName))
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

            var usedAnnualLeave = await GetUsedAnnualLeaveAsync(user.FullName, leaveDate.Year);
            if (usedAnnualLeave >= AnnualLeaveAllowance)
                return BadRequest("Cuti sudah habis");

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
                Approver = await BuildApproverListAsync(user.FullName),
                DateCreated = GetNowWib()
            };

            _db.Leaves.Add(leave);
            await _db.SaveChangesAsync();

            await AddNotificationAsync(
                user.Id,
                "cuti",
                "Pengajuan Cuti Dikirim",
                $"Pengajuan cuti kamu untuk {leave.LeaveDate:dd MMM yyyy} sedang menunggu persetujuan.",
                "Leave",
                leave.Id);
            await AddApprovalNotificationsAsync(
                leave.Approver,
                "Approval Cuti Baru",
                $"{user.FullName} mengajukan cuti untuk {leave.LeaveDate:dd MMM yyyy}.",
                "Leave",
                leave.Id);
            await _db.SaveChangesAsync();

            return CreatedAtAction(nameof(GetById), new { id = leave.Id }, leave);
        }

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

            if (leave.Status != 0)
                return BadRequest("Request leave sudah diproses.");

            if (!IsApproverInList(leave.Approver, approver.FullName))
                return Forbid();

            leave.Status = 1;
            leave.ApprovedBy = approver.FullName;
            leave.ApprovalDate = GetNowWib();

            var requester = await _db.Users.FirstOrDefaultAsync(u => u.FullName == leave.FullName && u.IsActive);
            if (requester != null)
            {
                await AddNotificationAsync(
                    requester.Id,
                    "cuti",
                    "Cuti Disetujui",
                    $"Pengajuan cuti kamu pada {leave.LeaveDate:dd MMM yyyy} disetujui oleh {approver.FullName}.",
                    "Leave",
                    leave.Id);
            }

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
