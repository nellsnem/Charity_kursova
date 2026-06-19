namespace CharityUnityAPI.Models
{
    public class CreateProjectModel
    {
        public int IdUser { get; set; }
        public string ProjectName { get; set; }
        public string ProjectDescription { get; set; }
        public string StartDate { get; set; }
        public string EndDate { get; set; }
        public decimal PlannedBudget { get; set; }
        public string OrganizerPassport { get; set; }
        public string DocumentFileUrl { get; set; }
        public bool HasEvent { get; set; }
        public string EventDescription { get; set; }
        public string EventDate { get; set; }
        public string Location { get; set; }
        public int MaxSeats { get; set; }
    }

    public class StatusUpdateRequest { public int ProjectId { get; set; } public string Status { get; set; } }

    public class DonationRequest {
        public int IdProject { get; set; }
        public int IdUser { get; set; }    
        public decimal Amount { get; set; }
    }

    public class CloseProjectRequest { public int ProjectId { get; set; } public int UserId { get; set; } }

    public class JoinEventRequest { public int EventId { get; set; } public int UserId { get; set; } }
}