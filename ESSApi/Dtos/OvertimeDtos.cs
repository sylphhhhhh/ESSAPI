namespace ESSApi.Dtos
{
    public class CreateOvertimeDto
    {
        public DateTime Date { get; set; }
        public TimeSpan StartTime { get; set; }
        public TimeSpan EndTime { get; set; }
        public string? Task { get; set; }
    }
}
