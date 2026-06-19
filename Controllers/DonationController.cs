using Microsoft.AspNetCore.Mvc;
using Npgsql;

namespace CharityUnityAPI.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class DonationController : ControllerBase
    {
        private readonly string _connectionString;

        public DonationController(IConfiguration configuration)
        {
            _connectionString = configuration.GetConnectionString("DefaultConnection");
        }

        [HttpGet("total")]
        public IActionResult GetTotalDonations()
        {
            string sql = "SELECT COALESCE(SUM(amount), 0) FROM donation;";

            try
            {
                using var connection = new NpgsqlConnection(_connectionString);
                connection.Open();

                using var command = new NpgsqlCommand(sql, connection);
                decimal totalAmount = Convert.ToDecimal(command.ExecuteScalar());

                return Ok(new { success = true, total = totalAmount });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = $"Помилка підключення до бази: {ex.Message}" });
            }
        }
    }
}