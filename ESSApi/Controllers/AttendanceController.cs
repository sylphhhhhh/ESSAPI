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
    public class AttendanceController : ControllerBase
    {
        private readonly ApplicationDbContext _db;

        private readonly CloudinaryService _cloudinaryService;

        private static readonly TimeZoneInfo WibZone = TimeZoneInfo.FindSystemTimeZoneById("SE Asia Standard Time");

        public AttendanceController(ApplicationDbContext db, CloudinaryService cloudinaryService)
        {
            _db = db;

            var wibTime = DateTime.UtcNow.AddHours(7);

            _cloudinaryService = cloudinaryService;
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

        private async Task<bool> HasApprovedOutofofficeAsync(int userId, DateTime attendanceDate)
        {
            var fullName = await _db.Users
                .Where(u => u.Id == userId && u.IsActive)
                .Select(u => u.FullName)
                .FirstOrDefaultAsync();

            if (fullName == null)
                return false;

            var date = attendanceDate.Date;

            return await _db.Outofoffices
                .AnyAsync(o =>
                    o.FullName == fullName &&
                    o.OutofofficeDate.Date == date &&
                    o.Status == 1);
        }

        private static double HaversineRumusGeolocation(double lat1Degree, double lon1Degree, double lat2Degree, double lon2Degree)
        {
            const double EarthR = 6371000;

            double lat1 = lat1Degree * Math.PI / 180.0;
            double lat2 = lat2Degree * Math.PI / 180.0;
            double dLat = (lat2Degree - lat1Degree) * Math.PI / 180.0;
            double dLon = (lon2Degree - lon1Degree) * Math.PI / 180.0;

            double a =
                Math.Sin(dLat / 2) * Math.Sin(dLat / 2) +
                Math.Cos(lat1) * Math.Cos(lat2) *
                Math.Sin(dLon / 2) * Math.Sin(dLon / 2);

            double b = 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));

            double c = EarthR * b;

            return c;
        }

        [HttpGet("user/{userId}")]
        public async Task<ActionResult<IEnumerable<Attendance>>> GetByUser (int userId, int? month, int? year)
        {
            var currentUserId = GetCurrentUserId();

            if (userId != currentUserId && !IsAdmin())
                return Forbid();

            var query = _db.Attendances
                .Include(a => a.Office)
                .Include(a => a.User)
                .Where(a => a.UserId == userId);

            if (month.HasValue)
                query = query.Where(a => a.DateCreated.Month == month.Value);

            if (year.HasValue)
                query = query.Where(a => a.DateCreated.Year == year.Value);

            var list = await query
                .OrderByDescending(a => a.DateCreated)
                .ToListAsync();

            return Ok(list);
        }

        [HttpGet("{id}")]
        public async Task<ActionResult<Attendance>> GetByID(int id)
        {
            var currentUserId = GetCurrentUserId();

            var att = await _db.Attendances
                .Include(a => a.Office)
                .Include(a => a.User)
                .FirstOrDefaultAsync(a => a.Id == id);

            if (att == null)
                return NotFound();

            if (att.UserId != currentUserId && !IsAdmin())
                return Forbid();

            return Ok(att);
        }

        [HttpGet("office")]
        public async Task<ActionResult> GetMyOffice()
        {
            var currentUserId = GetCurrentUserId();

            var user = await _db.Users
                .Include(u => u.Office)
                .FirstOrDefaultAsync(u => u.Id == currentUserId);

            if (user == null || !user.IsActive)
                return Unauthorized("User tidak valid / tidak aktif.");

            if (user.Office == null)
                return NotFound("Office tidak ditemukan.");

            return Ok(new
            {
                user.Office.Id,
                user.Office.OfficeName,
                user.Office.Latitude,
                user.Office.Longitude,
                user.Office.RadiusMeter
            });
        }

        [HttpPost("checkin")]
        [Consumes("multipart/form-data")]
        public async Task<ActionResult> CheckIn([FromForm] AttendanceCheckInDto dto)
        {
            var currentUserId = GetCurrentUserId();

            var user = await _db.Users
                .Include(u => u.Office)
                .FirstOrDefaultAsync(u => u.Id == currentUserId);

            if (user == null || !user.IsActive)
                return BadRequest("User tidak valid / tidak aktif.");

            var office = user.Office;

            if (office == null)
                return BadRequest("Perusahaan tidak ditemukan.");

            var today = GetNowWib().Date;

            var existing = await _db.Attendances
                .FirstOrDefaultAsync(a => a.UserId == currentUserId && a.DateCreated >= today);

            if (existing != null)
                return BadRequest("Sudah melakukan checkin hari ini.");

            var hasApprovedOutofoffice = await HasApprovedOutofofficeAsync(currentUserId, today);

            if (!hasApprovedOutofoffice)
            {
                var distance = HaversineRumusGeolocation(
                    office.Latitude, office.Longitude,
                    dto.Latitude, dto.Longitude);

                if (distance > office.RadiusMeter)
                    return BadRequest("Tidak di dalam radius kantor");
            }

            var photoUrl = default(string);
            var photoPublicId = default(string);

            if (dto.Photo != null && dto.Photo.Length > 0)
            {
                var upload = await _cloudinaryService.UploadImageAsync(
                    dto.Photo,
                    $"attendance/{currentUserId}/{today:yyyyMMdd}"
                );

                photoUrl = upload.SecureUrl.ToString();
                photoPublicId = upload.PublicId;
            }

            var attendance = new Attendance
            {
                UserId = currentUserId,
                OfficeId = user.OfficeId,
                DateCreated = today,
                CheckInTime = GetNowWib(),
                CheckInLatitude = dto.Latitude,
                CheckInLongitude = dto.Longitude,
                Status = "Present",
                PhotoUrl = photoUrl,
                PhotoPublicId = photoPublicId
            };

            _db.Attendances.Add(attendance);
            await _db.SaveChangesAsync();

            return CreatedAtAction(nameof(GetByID), new { id = attendance.Id }, attendance);
        }

        [HttpPut("BreakOut/{id}")]
        public async Task<ActionResult> BreakOut(int id, [FromBody] AttendanceBreakDto dto)
        {
            var currentUserId = GetCurrentUserId();

            var attendance = await _db.Attendances.FindAsync(id);

            if (attendance == null)
                return NotFound("Absen tidak ditemukan.");

            if (attendance.UserId != currentUserId && !IsAdmin())
                return Forbid();

            if (attendance.CheckInTime == null)
                return BadRequest("Belum melakukan absen.");

            if (attendance.CheckOutTime != null)
                return BadRequest("Sudah melakukan check out.");

            if (attendance.BreakOutTime != null)
                return BadRequest("Sudah melakukan break out.");

            if (attendance.BreakInTime != null)
                return BadRequest("Sudah melakukan break in hari ini.");

            var office = await _db.Offices.FindAsync(attendance.OfficeId);

            if (office == null)
                return BadRequest("Office tidak ditemukan.");

            var hasApprovedOutofoffice = await HasApprovedOutofofficeAsync(attendance.UserId, attendance.DateCreated);

            if (!hasApprovedOutofoffice)
            {
                var distance = HaversineRumusGeolocation(
                    office.Latitude, office.Longitude,
                    dto.Latitude, dto.Longitude);

                if (distance > office.RadiusMeter)
                    return BadRequest("Tidak di dalam radius kantor");
            }

            attendance.BreakOutTime = GetNowWib();
            attendance.BreakOutLatitude = dto.Latitude;
            attendance.BreakOutLongitude = dto.Longitude;

            await _db.SaveChangesAsync();

            return Ok(attendance);
        }

        [HttpPut("BreakIn/{id}")]
        public async Task<ActionResult> BreakIn(int id, [FromBody] AttendanceBreakDto dto)
        {
            var currentUserId = GetCurrentUserId();

            var attendance = await _db.Attendances.FindAsync(id);

            if (attendance == null)
                return NotFound("Absen tidak ditemukan");

            if (attendance.UserId != currentUserId && !IsAdmin())
                return Forbid();

            if (attendance.CheckInTime == null)
                return BadRequest("Belum melakukan absen.");

            if (attendance.CheckOutTime != null)
                return BadRequest("Sudah melakukan check out.");

            if (attendance.BreakOutTime == null)
                return BadRequest("Belum melakukan break out.");

            if (attendance.BreakInTime != null)
                return BadRequest("Sudah melakukan break in hari ini.");

            var office = await _db.Offices.FindAsync(attendance.OfficeId);

            if (office == null)
                return BadRequest("Office tidak ditemukan.");

            var hasApprovedOutofoffice = await HasApprovedOutofofficeAsync(attendance.UserId, attendance.DateCreated);

            if (!hasApprovedOutofoffice)
            {
                var distance = HaversineRumusGeolocation(
                    office.Latitude, office.Longitude,
                    dto.Latitude, dto.Longitude);

                if (distance > office.RadiusMeter)
                    return BadRequest("Tidak di dalam radius kantor");
            }

            attendance.BreakInTime = GetNowWib();
            attendance.BreakInLatitude = dto.Latitude;
            attendance.BreakInLongitude = dto.Longitude;

            await _db.SaveChangesAsync();

            return Ok(attendance);
        }

        [HttpPut("checkout/{id}")]
        public async Task<ActionResult> CheckOut(int id, [FromBody] AttendanceCheckOutDto dto)
        {
            var currentUserId = GetCurrentUserId();

            var attendance = await _db.Attendances.FindAsync(id);

            if (attendance == null)
                return NotFound("Absen tidak ditemukan.");

            if (attendance.UserId != currentUserId && !IsAdmin())
                return Forbid();

            if (attendance.CheckOutTime != null)
                return BadRequest("Sudah check-out.");

            var office = await _db.Offices.FindAsync(attendance.OfficeId);

            if (office == null)
                return BadRequest("Office tidak ditemukan.");

            var hasApprovedOutofoffice = await HasApprovedOutofofficeAsync(attendance.UserId, attendance.DateCreated);

            if (!hasApprovedOutofoffice)
            {
                var distance = HaversineRumusGeolocation(
                    office.Latitude, office.Longitude,
                    dto.Latitude, dto.Longitude);

                if (distance > office.RadiusMeter)
                    return BadRequest("Tidak di dalam radius kantor");
            }

            attendance.CheckOutTime = GetNowWib();
            attendance.CheckOutLatitude = dto.Latitude;
            attendance.CheckOutLongitude = dto.Longitude;

            await _db.SaveChangesAsync();

            return Ok(attendance);
        }
    }
}
