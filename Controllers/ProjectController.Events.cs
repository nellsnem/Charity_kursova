using Microsoft.AspNetCore.Mvc;
using Npgsql;
using CharityUnityAPI.Models;

namespace CharityUnityAPI.Controllers
{
    
    public partial class ProjectController
    {
        [HttpGet("event/{eventId}/participation")]
        public IActionResult GetEventParticipation(int eventId, [FromQuery] int userId)
        {
            try
            {
                using var connection = new NpgsqlConnection(_connectionString);
                connection.Open();

                using var cmdCount = new NpgsqlCommand("SELECT COUNT(*) FROM participation WHERE id_event = @id;", connection);
                cmdCount.Parameters.AddWithValue("@id", eventId);
                int joinedCount = Convert.ToInt32(cmdCount.ExecuteScalar());

                using var cmdCheck = new NpgsqlCommand("SELECT COUNT(*) FROM participation WHERE id_event = @id AND id_user = @userId;", connection);
                cmdCheck.Parameters.AddWithValue("@id", eventId);
                cmdCheck.Parameters.AddWithValue("@userId", userId);
                bool isUserJoined = Convert.ToInt32(cmdCheck.ExecuteScalar()) > 0;

                return Ok(new { joinedCount = joinedCount, isUserJoined = isUserJoined });
            }
            catch (Exception ex) { return StatusCode(500, ex.Message); }
        }

        [HttpPost("event/join")]
        public IActionResult JoinEvent([FromBody] JoinEventRequest request)
        {
            try
            {
                using var connection = new NpgsqlConnection(_connectionString);
                connection.Open();

                using var command = new NpgsqlCommand("INSERT INTO participation (id_event, id_user) VALUES (@eventId, @userId);", connection);
                command.Parameters.AddWithValue("@eventId", request.EventId);
                command.Parameters.AddWithValue("@userId", request.UserId);
                command.ExecuteNonQuery();

                return Ok(new
                {
                    success = true,
                    message = "Ви успішно записалися на захід!"
                });
            }
            catch (Exception)
            {
                return StatusCode(500, new
                {
                    success = false,
                    message = "Помилка запису."
                });
            }
        }

        [HttpGet("user/{userId}/events")]
        public IActionResult GetUserEvents(int userId)
        {
            string sql = @"SELECT p.project_name, e.event_description, TO_CHAR(e.event_date, 'DD.MM.YYYY'), e.event_date, e.location
                   FROM participation pt 
                   JOIN event e ON pt.id_event = e.id_event 
                   JOIN project p ON e.id_project = p.id_project
                   WHERE pt.id_user = @userId ORDER BY e.event_date DESC;";
            try
            {
                var events = new List<object>();
                using var connection = new NpgsqlConnection(_connectionString);
                connection.Open();
                using var command = new NpgsqlCommand(sql, connection);
                command.Parameters.AddWithValue("@userId", userId);
                using var reader = command.ExecuteReader();
                while (reader.Read())
                {
                    events.Add(new
                    {
                        projectName = reader.GetString(0),
                        eventDescription = reader.GetString(1),
                        eventDateStr = reader.GetString(2),
                        status = reader.GetDateTime(3) < DateTime.Today ? "Відвідано" : "Очікується",
                        location = reader.GetString(4)
                    });
                }
                return Ok(events);
            }
            catch (Exception ex)
            {
                return StatusCode(500, ex.Message);
            }
        }
        [HttpGet("event/{eventId}/participants-list")]
        public IActionResult GetEventParticipantsList(int eventId, [FromQuery] int currentUserId = 0)
        {
            try
            {
                using var connection = new NpgsqlConnection(_connectionString);
                connection.Open();

                 
                bool isOwner = false;
                if (currentUserId > 0)
                {
                    using var checkCmd = new NpgsqlCommand(@"
                SELECT COUNT(*) FROM event e 
                JOIN project p ON e.id_project = p.id_project 
                WHERE e.id_event = @eventId AND p.id_user = @userId", connection);
                    checkCmd.Parameters.AddWithValue("@eventId", eventId);
                    checkCmd.Parameters.AddWithValue("@userId", currentUserId);
                    isOwner = Convert.ToInt32(checkCmd.ExecuteScalar()) > 0;
                }

                
                string sql = @"
            SELECT 
                u.pib, 
                u.phone_number,
                pt.participation_date,
                ROW_NUMBER() OVER (ORDER BY pt.participation_date ASC) as queue_number
            FROM participation pt
            JOIN ""user"" u ON pt.id_user = u.id_user
            WHERE pt.id_event = @eventId;";

                var participants = new List<object>();
                using var command = new NpgsqlCommand(sql, connection);
                command.Parameters.AddWithValue("@eventId", eventId);

                using var reader = command.ExecuteReader();
                while (reader.Read())
                {
                    participants.Add(new
                    {
                        queueNumber = reader.GetInt64(3),
                        pib = reader.GetString(0),
                        phone = isOwner ? reader.GetString(1) : ""  
                    });
                }

                 
                return Ok(new
                {
                    isOwner = isOwner,
                    list = participants
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, ex.Message);
            }

        }

    }
}