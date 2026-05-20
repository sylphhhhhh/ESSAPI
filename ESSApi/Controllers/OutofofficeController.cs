using ESSApi.Data;
using ESSApi.Dtos;
using ESSApi.Models;
using ESSApi.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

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
    }
}
