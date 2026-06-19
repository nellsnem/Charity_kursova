using Microsoft.AspNetCore.Mvc;
using Npgsql;
using CharityUnityAPI.Models; 

namespace CharityUnityAPI.Controllers
{
    [ApiController]
    [Route("api/[controller]")]

    public partial class ProjectController : ControllerBase
    {
        private readonly string _connectionString;

        public ProjectController(IConfiguration configuration)
        {
            _connectionString = configuration.GetConnectionString("DefaultConnection");
        }

        [HttpPost("create")]
        public IActionResult CreateProject([FromBody] CreateProjectModel model)
        {
            if (model.PlannedBudget < 100) return BadRequest(new { success = false, message = "Бюджет проєкту повинен бути не менше 100 грн!" });
            if (string.IsNullOrWhiteSpace(model.ProjectName) || model.ProjectName.Trim().Length < 5) return BadRequest(new { success = false, message = "Назва проєкту занадто коротка!" });

            if (DateTime.TryParse(model.StartDate, out DateTime startD) && DateTime.TryParse(model.EndDate, out DateTime endD))
            {
                if (startD < DateTime.Today) return BadRequest(new { success = false, message = "Дата початку збору не може бути в минулому!" });
                if (endD <= startD) return BadRequest(new { success = false, message = "Дата завершення має бути більшою за дату початку!" });
            }
            else return BadRequest(new { success = false, message = "Помилка передачі форматів дати!" });

            if (model.HasEvent)
            {
                if (string.IsNullOrWhiteSpace(model.EventDescription) || string.IsNullOrWhiteSpace(model.Location)) return BadRequest(new { success = false, message = "Заповніть опис та локацію заходу!" });
                if (DateTime.TryParse(model.EventDate, out DateTime evDate) && (evDate < startD || evDate > endD)) return BadRequest(new { success = false, message = "Дата заходу має бути всередині термінів проєкту!" });
                if (model.MaxSeats < 1) return BadRequest(new { success = false, message = "Кількість місць має бути не менше 1!" });
            }

            string projectSql = @"INSERT INTO project (id_user, project_name, project_description, start_date, end_date, planned_budget, status, organizer_passport, document_file_url) 
                                  VALUES (@id_user, @name, @desc, CAST(@start AS DATE), CAST(@end AS DATE), @budget, 'На модерації', @passport, @doc) RETURNING id_project;";

            string eventSql = @"INSERT INTO event (id_project, event_description, event_date, location, max_seats) 
                                VALUES (@id_project, @event_desc, CAST(@event_date AS DATE), @location, @max_seats);";

            try
            {
                using var connection = new NpgsqlConnection(_connectionString);
                connection.Open();
                using var transaction = connection.BeginTransaction();

                using var cmdProj = new NpgsqlCommand(projectSql, connection, transaction);
                cmdProj.Parameters.AddWithValue("@id_user", model.IdUser);
                cmdProj.Parameters.AddWithValue("@name", model.ProjectName.Trim());
                cmdProj.Parameters.AddWithValue("@desc", model.ProjectDescription.Trim());
                cmdProj.Parameters.AddWithValue("@start", model.StartDate);
                cmdProj.Parameters.AddWithValue("@end", model.EndDate);
                cmdProj.Parameters.AddWithValue("@budget", model.PlannedBudget);
                cmdProj.Parameters.AddWithValue("@passport", model.OrganizerPassport.Trim());
                cmdProj.Parameters.AddWithValue("@doc", model.DocumentFileUrl ?? (object)DBNull.Value);

                int newProjectId = Convert.ToInt32(cmdProj.ExecuteScalar());

                if (model.HasEvent && newProjectId > 0)
                {
                    using var cmdEvent = new NpgsqlCommand(eventSql, connection, transaction);
                    cmdEvent.Parameters.AddWithValue("@id_project", newProjectId);
                    cmdEvent.Parameters.AddWithValue("@event_desc", model.EventDescription.Trim());
                    cmdEvent.Parameters.AddWithValue("@event_date", model.EventDate);
                    cmdEvent.Parameters.AddWithValue("@location", model.Location.Trim());
                    cmdEvent.Parameters.AddWithValue("@max_seats", model.MaxSeats);
                    cmdEvent.ExecuteNonQuery();
                }

                transaction.Commit();
                return Ok(new { success = true, message = "Проєкт успішно надіслано на модерацію!" });
            }
            catch (Exception ex) { return StatusCode(500, new { success = false, message = $"Помилка БД: {ex.Message}" }); }
        }

        [HttpGet("moderation")]
        public IActionResult GetProjectsForModeration()
        {
            string sql = @"SELECT p.id_project, p.project_name, p.planned_budget, p.organizer_passport, p.document_file_url, u.pib 
                           FROM project p JOIN ""user"" u ON p.id_user = u.id_user WHERE p.status = 'На модерації' ORDER BY p.id_project DESC;";
            try
            {
                var projects = new List<object>();
                using var connection = new NpgsqlConnection(_connectionString);
                connection.Open();
                using var command = new NpgsqlCommand(sql, connection);
                using var reader = command.ExecuteReader();
                while (reader.Read())
                {
                    projects.Add(new { idProject = reader.GetInt32(0), projectName = reader.GetString(1), plannedBudget = reader.GetDecimal(2), organizerPassport = reader.IsDBNull(3) ? "" : reader.GetString(3), documentFileUrl = reader.IsDBNull(4) ? "" : reader.GetString(4), pib = reader.GetString(5) });
                }
                return Ok(projects);
            }
            catch (Exception ex) { return StatusCode(500, new { success = false, message = ex.Message }); }
        }

        [HttpPost("update-status")]
        public IActionResult UpdateStatus([FromBody] StatusUpdateRequest request)
        {
            try
            {
                using var connection = new NpgsqlConnection(_connectionString);
                connection.Open();
                using var command = new NpgsqlCommand("UPDATE project SET status = @status WHERE id_project = @projectId;", connection);
                command.Parameters.AddWithValue("@status", request.Status);
                command.Parameters.AddWithValue("@projectId", request.ProjectId);
                command.ExecuteNonQuery();
                return Ok(new { success = true, message = $"Статус змінено на '{request.Status}'!" });
            }
            catch (Exception ex) { return StatusCode(500, new { success = false, message = ex.Message }); }
        }

        [HttpGet("active")]
        public IActionResult GetActiveProjects()
        {
            string sql = "SELECT id_project, project_name, project_description, planned_budget, organizer_passport, status FROM project WHERE status = 'Активний' ORDER BY id_project DESC;";
            try
            {
                var projects = new List<object>();
                using var connection = new NpgsqlConnection(_connectionString);
                connection.Open();
                using var command = new NpgsqlCommand(sql, connection);
                using var reader = command.ExecuteReader();
                while (reader.Read())
                {
                    projects.Add(new { idProject = reader.GetInt32(0), projectName = reader.GetString(1), projectDescription = reader.GetString(2), plannedBudget = reader.GetDecimal(3), organizerPassport = reader.IsDBNull(4) ? "" : reader.GetString(4), status = reader.GetString(5) });
                }
                return Ok(projects);
            }
            catch (Exception ex) { return StatusCode(500, $"Помилка БД: {ex.Message}"); }
        }

        [HttpGet("latest-two")]
        public IActionResult GetLatestTwoProjects()
        {
            string sql = "SELECT id_project, project_name, project_description, planned_budget, organizer_passport FROM project WHERE status = 'Активний' ORDER BY id_project DESC LIMIT 2;";
            try
            {
                var projects = new List<object>();
                using var connection = new NpgsqlConnection(_connectionString);
                connection.Open();
                using var command = new NpgsqlCommand(sql, connection);
                using var reader = command.ExecuteReader();
                while (reader.Read())
                {
                    projects.Add(new { idProject = reader.GetInt32(0), projectName = reader.GetString(1), projectDescription = reader.GetString(2), plannedBudget = reader.GetDecimal(3), organizerPassport = reader.IsDBNull(4) ? "" : reader.GetString(4) });
                }
                return Ok(projects);
            }
            catch (Exception ex) { return StatusCode(500, $"Помилка БД: {ex.Message}"); }
        }

        [HttpGet("{id}")]
        public IActionResult GetProjectById(int id)
        {
            string sql = @"SELECT p.id_project, p.project_name, p.project_description, p.planned_budget, p.status, p.organizer_passport, 
                                  TO_CHAR(p.start_date, 'DD.MM.YYYY'), TO_CHAR(p.end_date, 'DD.MM.YYYY'),
                                  e.id_event, e.event_description, TO_CHAR(e.event_date, 'YYYY-MM-DD'), e.location, e.max_seats
                           FROM project p LEFT JOIN event e ON p.id_project = e.id_project WHERE p.id_project = @id;";
            try
            {
                using var connection = new NpgsqlConnection(_connectionString);
                connection.Open();
                using var command = new NpgsqlCommand(sql, connection);
                command.Parameters.AddWithValue("@id", id);
                using var reader = command.ExecuteReader();

                if (!reader.Read()) return NotFound(new { message = "Проєкт не знайдено" });

                return Ok(new
                {
                    idProject = reader.GetInt32(0),
                    projectName = reader.GetString(1),
                    projectDescription = reader.GetString(2),
                    plannedBudget = reader.GetDecimal(3),
                    status = reader.GetString(4),
                    organizerPassport = reader.IsDBNull(5) ? "" : reader.GetString(5),
                    startDateStr = reader.GetString(6),
                    endDateStr = reader.GetString(7),
                    hasEvent = !reader.IsDBNull(8),
                    idEvent = reader.IsDBNull(8) ? 0 : reader.GetInt32(8),
                    eventDescription = reader.IsDBNull(9) ? "" : reader.GetString(9),
                    eventDateStr = reader.IsDBNull(10) ? "" : reader.GetString(10),
                    eventLocation = reader.IsDBNull(11) ? "" : reader.GetString(11),
                    maxSeats = reader.IsDBNull(12) ? 0 : reader.GetInt32(12)
                });
            }
            catch (Exception ex) { return StatusCode(500, $"Помилка: {ex.Message}"); }
        }

        [HttpGet("user/{userId}")]
        public IActionResult GetUserProjects(int userId)
        {
            string sql = @"SELECT p.id_project, p.project_name, p.planned_budget, p.status, COALESCE(SUM(d.amount), 0) AS collected
                           FROM project p LEFT JOIN donation d ON d.id_project = p.id_project
                           WHERE p.id_user = @userId GROUP BY p.id_project, p.project_name, p.planned_budget, p.status ORDER BY p.id_project DESC;";
            try
            {
                var projects = new List<object>();
                using var connection = new NpgsqlConnection(_connectionString);
                connection.Open();
                using var command = new NpgsqlCommand(sql, connection);
                command.Parameters.AddWithValue("@userId", userId);
                using var reader = command.ExecuteReader();
                while (reader.Read())
                {
                    projects.Add(new { idProject = reader.GetInt32(0), projectName = reader.GetString(1), plannedBudget = reader.GetDecimal(2), status = reader.GetString(3), collected = reader.GetDecimal(4) });
                }
                return Ok(projects);
            }
            catch (Exception ex) { return StatusCode(500, $"Помилка: {ex.Message}"); }
        }

        [HttpPost("close-manual")]
        public IActionResult CloseProject([FromBody] CloseProjectRequest request)
        {
            try
            {
                using var connection = new NpgsqlConnection(_connectionString);
                connection.Open();

                using var checkCmd = new NpgsqlCommand("SELECT COUNT(*) FROM project WHERE id_project = @id AND id_user = @userId;", connection);
                checkCmd.Parameters.AddWithValue("@id", request.ProjectId);
                checkCmd.Parameters.AddWithValue("@userId", request.UserId);
                if (Convert.ToInt32(checkCmd.ExecuteScalar()) == 0) return Forbid();

                using var closeCmd = new NpgsqlCommand("UPDATE project SET status = 'Виконаний' WHERE id_project = @id AND id_user = @userId;", connection);
                closeCmd.Parameters.AddWithValue("@id", request.ProjectId);
                closeCmd.Parameters.AddWithValue("@userId", request.UserId);
                closeCmd.ExecuteNonQuery();

                return Ok(new { success = true, message = "Проєкт успішно закрито!" });
            }
            catch (Exception ex) { return StatusCode(500, new { success = false, message = ex.Message }); }
        }

    }
}