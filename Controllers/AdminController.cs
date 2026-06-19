using Microsoft.AspNetCore.Mvc;
using Npgsql;

namespace CharityUnityAPI.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class AdminController : ControllerBase
    {
        private readonly string _connectionString;

        public AdminController(IConfiguration configuration)
        {
            _connectionString = configuration.GetConnectionString("DefaultConnection");
        }

        [HttpGet("statistics")]
        public IActionResult GetStatistics()
        {
            string sql = @"
                SELECT 
                    (SELECT COALESCE(SUM(amount), 0) FROM donation) AS TotalMoney,
                    (SELECT COUNT(*) FROM project WHERE status = 'Активний') AS ActiveProjects,
                    (SELECT COUNT(*) FROM project WHERE status = 'Виконаний') AS CompletedProjects,
                    (SELECT COUNT(*) FROM participation) AS TotalVolunteers;";

            try
            {
                using var connection = new NpgsqlConnection(_connectionString);
                connection.Open();

                using var command = new NpgsqlCommand(sql, connection);
                using var reader = command.ExecuteReader();

                if (reader.Read())
                {
                    return Ok(new
                    {
                        success = true,
                        totalMoney = reader.GetDecimal(0),
                        activeProjects = reader.GetInt32(1),
                        completedProjects = reader.GetInt32(2),
                        totalVolunteers = reader.GetInt32(3)
                    });
                }

                return BadRequest(new { success = false, message = "Не вдалося зчитати статистику." });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = $"Помилка бази даних: {ex.Message}" });
            }
        }
    }
}