namespace ESSApi.Dtos
{
    public class CreateLeaveDto
    {
        public DateTime LeaveDate { get; set; }
    }

    public class LeaveBalanceDto
    {
        public int Year { get; set; }
        public int TotalAllowance { get; set; }
        public int Used { get; set; }
        public int Remaining { get; set; }
        public bool CanRequest { get; set; }
        public string Message { get; set; } = string.Empty;
    }
}
