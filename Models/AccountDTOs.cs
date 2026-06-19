namespace CharityUnityAPI.Models
{
    public class LoginModel
    {
        public string PhoneNumber { get; set; }
        public string Password { get; set; }
    }

    public class RegisterModel
    {
        public string Pib { get; set; }
        public string PhoneNumber { get; set; }
        public string Password { get; set; }
    }
}