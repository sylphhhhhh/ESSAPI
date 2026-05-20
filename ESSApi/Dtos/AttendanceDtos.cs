namespace ESSApi.Dtos
{
    public class AttendanceCheckInDto
    {
        public int UserId { get; set; }
        public int OfficeId { get; set; }

        public double Latitude { get; set; }
        public double Longitude { get; set; }
        public IFormFile? Photo { get; set; }
    }

    public class AttendanceCheckOutDto
    {
        public int AttendanceId { get; set; }
        public int OfficeId { get; set; }
        public double Latitude { get; set; }
        public double Longitude { get; set; }
    }

    public class AttendanceBreakDto
    {
        public int OfficeId { get; set; }
        public double Latitude { get; set; }
        public double Longitude { get; set; }
    }
}
