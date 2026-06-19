using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json.Serialization;

namespace ESSApi.Models
{
    public class User
    {
        public int Id { get; set; }
        public string EmployeeCode { get; set; } = null!;
        public string FullName { get; set; } = null!;
        public string Email { get; set; } = null!;
        public string PasswordHash { get; set; } = null!;
        public string Role { get; set; } = "User";
        public bool IsActive { get; set; } = true;
        public string? PhoneNumber { get; set; }
        public string? Department { get; set; }
        public string? Position { get; set; }
        public DateTime? JoinDate { get; set; }
        public string? ProfilePhotoUrl { get; set; }
        public string? ProfilePhotoPublicId { get; set; }

        public int OfficeId { get; set; }

        [JsonIgnore]
        public Office? Office { get; set; }
        [JsonIgnore]
        public ICollection<RefreshToken>? RefreshTokens { get; set; }
        public DateTime DateCreated { get; set; }
    }

    public class RefreshToken
    {
        public int Id { get; set; }
        public int UserId { get; set; }
        public string Token { get; set; } = null!;
        public DateTime ExpiresAt { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? RevokedAt { get; set; }

        [JsonIgnore]
        public User? User { get; set; }
    }

    public class Notification
    {
        public int Id { get; set; }
        public int UserId { get; set; }
        public string Type { get; set; } = "pengumuman";
        public string Title { get; set; } = null!;
        public string Message { get; set; } = null!;
        public bool IsRead { get; set; }
        public bool IsArchived { get; set; }
        public string? ReferenceType { get; set; }
        public int? ReferenceId { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? ReadAt { get; set; }
        public DateTime? ArchivedAt { get; set; }

        [JsonIgnore]
        public User? User { get; set; }
    }

    public class Office
    {
        public int Id { get; set; }
        public string OfficeName { get; set; } = null!;

        public double Latitude { get; set; }
        public double Longitude { get; set; }
        public int RadiusMeter { get; set; }

        [JsonIgnore]
        public ICollection<User>? Users { get; set; }
        public DateTime DateCreated { get; set; }
    }

    public class Attendance
    {
        public int Id { get; set; }

        public int UserId { get; set; }
        public int OfficeId { get; set; }

        public DateTime DateCreated { get; set; }
        public DateTime? CheckInTime { get; set; }
        public DateTime? BreakOutTime { get; set; }
        public DateTime? BreakInTime { get; set; }
        public DateTime? CheckOutTime { get; set; }
        public int? WorkDurationMinutes { get; set; }

        public double? CheckInLatitude { get; set; }
        public double? CheckInLongitude { get; set; }
        public double? BreakOutLatitude { get; set; }
        public double? BreakOutLongitude { get; set; }
        public double? BreakInLatitude { get; set; }
        public double? BreakInLongitude { get; set; }
        public double? CheckOutLatitude { get; set; }
        public double? CheckOutLongitude { get; set; }
        public string? PhotoUrl { get; set; }
        public string? PhotoPublicId { get; set; }
        public string Status { get; set; } = "Present";

        [JsonIgnore]
        public User? User { get; set; }
        [JsonIgnore]
        public Office? Office { get; set; }
    }

    public class Outofoffice
    {
        public  int Id { get; set; }
        public DateTime OutofofficeDate { get; set; }
        public string? FullName { get; set; }
        public int Status { get; set; }
        public string? Approver { get; set; }
        public string? ApprovedBy { get; set; }
        public DateTime? DateCreated { get; set; }
        public DateTime? ApproverDate { get; set; }
    }

    public class Leave
    {
        public int Id { get; set; }
        public DateTime LeaveDate { get; set; }
        public string FullName { get; set; }
        public int Status { get; set; }
        public string? Approver { get; set; }
        public string? ApprovedBy { get; set; }
        public DateTime? DateCreated { get; set; }
        public DateTime? ApprovalDate { get; set; }
    }

    public class Hierarchy
    {
        public int Id { get; set; }
        public string? Fullname { get; set; }
        public string? Supervisor { get; set; }
        public string? DateCreated { get; set; }
    }

    public class Overtime
    {
        [Key]
        public int Id { get; set; }
        public string Fullname { get; set; } = null!;
        public DateTime Date { get; set; }
        public TimeSpan StartTime { get; set; }
        public TimeSpan EndTime { get; set; }
        public string? Task { get; set; }
        public int Status { get; set; }
        public string? Approver { get; set; }
        public string? ApprovedBy { get; set; }
        public DateTime? DateCreated { get; set; }
        public DateTime? ApprovalDate { get; set; }
    }
}
