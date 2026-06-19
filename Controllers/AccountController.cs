using Microsoft.AspNetCore.Mvc;
using Npgsql;
using CharityUnityAPI.Models;

namespace CharityUnityAPI.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class AccountController : ControllerBase
    {
        private readonly string _connectionString;

        public AccountController(IConfiguration configuration)
        {
            _connectionString = configuration.GetConnectionString("DefaultConnection");
        }

        [HttpPost("login")]
        public IActionResult Login([FromBody] LoginModel model)
        {
            if (string.IsNullOrWhiteSpace(model.PhoneNumber) || !model.PhoneNumber.StartsWith("+380") || model.PhoneNumber.Length != 13)
            {
                return BadRequest(new { success = false, message = "Некоректний формат номера телефону." });
            }

            string sql = "SELECT id_user, pib, password_hash FROM \"user\" WHERE phone_number = @phone;";

            try
            {
                using var connection = new NpgsqlConnection(_connectionString);
                connection.Open();

                using var command = new NpgsqlCommand(sql, connection);
                command.Parameters.AddWithValue("@phone", model.PhoneNumber);

                using var reader = command.ExecuteReader();
                if (reader.Read())
                {
                    bool isPasswordValid = BCrypt.Net.BCrypt.Verify(model.Password, reader["password_hash"].ToString());

                    if (isPasswordValid)
                    {
                        return Ok(new
                        {
                            success = true,
                            message = "Успішний вхід!",
                            userName = reader["pib"].ToString(),
                            userId = Convert.ToInt32(reader["id_user"])
                        });
                    }
                    return BadRequest(new { success = false, message = "Невірний пароль!" });
                }

                return NotFound(new { success = false, message = "Користувача з таким номером не знайдено." });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = $"Помилка сервера: {ex.Message}" });
            }
        }

        [HttpPost("register")]
        public IActionResult Register([FromBody] RegisterModel model)
        {
            if (string.IsNullOrWhiteSpace(model.PhoneNumber) || !model.PhoneNumber.StartsWith("+380") || model.PhoneNumber.Length != 13)
            {
                return BadRequest(new { success = false, message = "Некоректний формат телефону (+380XXXXXXXXX)." });
            }

            if (string.IsNullOrWhiteSpace(model.Pib) || model.Pib.Trim().Split(' ').Length < 2)
            {
                return BadRequest(new { success = false, message = "Вкажіть повне Прізвище та Ім'я." });
            }

            if (string.IsNullOrWhiteSpace(model.Password) || model.Password.Length < 4)
            {
                return BadRequest(new { success = false, message = "Пароль має містити мінімум 4 символи." });
            }

            string sql = "INSERT INTO \"user\" (pib, phone_number, password_hash) VALUES (@pib, @phone, @pass);";

            try
            {
                string hashedPassword = BCrypt.Net.BCrypt.HashPassword(model.Password);

                using var connection = new NpgsqlConnection(_connectionString);
                connection.Open();

                using var command = new NpgsqlCommand(sql, connection);
                command.Parameters.AddWithValue("@pib", model.Pib.Trim());
                command.Parameters.AddWithValue("@phone", model.PhoneNumber.Trim());

                command.Parameters.AddWithValue("@pass", hashedPassword);

                command.ExecuteNonQuery();
                return Ok(new { success = true, message = "Користувача успішно зареєстровано!" });
            }
            catch (PostgresException ex) when (ex.SqlState == "23505")
            {
                return BadRequest(new { success = false, message = "Користувач з таким номером телефону вже існує." });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = $"Помилка сервера: {ex.Message}" });
            }
        }
    }
}