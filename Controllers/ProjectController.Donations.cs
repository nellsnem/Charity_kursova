using Microsoft.AspNetCore.Mvc;
using Npgsql;
using CharityUnityAPI.Models;

namespace CharityUnityAPI.Controllers
{
    public partial class ProjectController
    {
        [HttpGet("user-donations")]
        public IActionResult GetUserDonations([FromQuery] int userId) 
        {
            string sql = @"SELECT d.amount, TO_CHAR(d.donation_date, 'DD.MM.YYYY HH24:MI'), p.project_name, u.pib 
                           FROM donation d 
                           JOIN project p ON d.id_project = p.id_project 
                           JOIN ""user"" u ON d.id_user = u.id_user
                           WHERE d.id_user = @userId 
                           ORDER BY d.donation_date DESC;";
            try
            {
                var donations = new List<object>();
                using var connection = new NpgsqlConnection(_connectionString);
                connection.Open();
                using var command = new NpgsqlCommand(sql, connection);
                command.Parameters.AddWithValue("@userId", userId);
                using var reader = command.ExecuteReader();
                while (reader.Read())
                {
                    donations.Add(new { amount = reader.GetDecimal(0), dateStr = reader.GetString(1), projectName = reader.GetString(2), pib = reader.GetString(3) });
                }
                return Ok(donations);
            }
            catch (Exception ex) { return StatusCode(500, $"Помилка: {ex.Message}"); }
        }

        [HttpGet("{id}/donations-sum")]
        public IActionResult GetDonationsSum(int id)
        {
            try
            {
                using var connection = new NpgsqlConnection(_connectionString);
                connection.Open();
                using var command = new NpgsqlCommand("SELECT COALESCE(SUM(amount), 0) FROM donation WHERE id_project = @id;", connection);
                command.Parameters.AddWithValue("@id", id);
                return Ok(new { totalAmount = Convert.ToDecimal(command.ExecuteScalar()) });
            }
            catch (Exception ex) { return StatusCode(500, $"Помилка: {ex.Message}"); }
        }

        [HttpPost("donate")]
        public IActionResult Donate([FromBody] DonationRequest request)
        {
            if (request.Amount <= 0) return BadRequest(new { success = false, message = "Сума повинна бути більше 0" });
            if (request.IdUser <= 0)
                return BadRequest(new { success = false, message = "Користувач не авторизований. IdUser = " + request.IdUser });

            string insertDonationSql = "INSERT INTO donation (id_project, id_user, amount, donation_date) VALUES (@idProject, @idUser, @amount, NOW());";
            string checkBudgetSql = "SELECT p.planned_budget, COALESCE(SUM(d.amount), 0) FROM project p LEFT JOIN donation d ON p.id_project = d.id_project WHERE p.id_project = @idProject GROUP BY p.planned_budget;";
            string closeProjectSql = "UPDATE project SET status = 'Виконаний' WHERE id_project = @idProject;";

            try
            {
                using var connection = new NpgsqlConnection(_connectionString);
                connection.Open();
                using var transaction = connection.BeginTransaction();

                using (var cmdDonation = new NpgsqlCommand(insertDonationSql, connection, transaction))
                {
                    cmdDonation.Parameters.AddWithValue("@idProject", request.IdProject);
                    cmdDonation.Parameters.AddWithValue("@idUser", request.IdUser); 
                    cmdDonation.Parameters.AddWithValue("@amount", request.Amount);
                    cmdDonation.ExecuteNonQuery();
                }

                decimal plannedBudget = 0, totalCollected = 0;
                using (var cmdCheck = new NpgsqlCommand(checkBudgetSql, connection, transaction))
                {
                    cmdCheck.Parameters.AddWithValue("@idProject", request.IdProject);
                    using var reader = cmdCheck.ExecuteReader();
                    if (reader.Read())
                    {
                        plannedBudget = reader.GetDecimal(0);
                        totalCollected = reader.GetDecimal(1);
                    }
                }

                if (totalCollected >= plannedBudget && plannedBudget > 0)
                {
                    using var cmdClose = new NpgsqlCommand(closeProjectSql, connection, transaction);
                    cmdClose.Parameters.AddWithValue("@idProject", request.IdProject);
                    cmdClose.ExecuteNonQuery();
                }

                transaction.Commit();
                return Ok(new { success = true, isClosed = totalCollected >= plannedBudget });
            }
            catch (PostgresException ex) when (ex.SqlState == "22003")
            {
                return BadRequest(new { success = false, message = "Сума пожертви занадто велика! Будь ласка, введіть реальну суму (максимум 10 000 000 грн)." });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }
    }
}