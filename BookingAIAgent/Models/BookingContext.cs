namespace BookingAIAgent.Models
{
    public class BookingContext
    {
        public string MovieName { get; set; } = "";
        public string City { get; set; } = "";
        public string Date { get; set; } = "";       // e.g. "2026-01-07" or "today/tomorrow" resolved on your side
        public string ShowTime { get; set; } = "";   // e.g. "19:30"
        public int Tickets { get; set; }
        public string SeatPreference { get; set; } = "any";

        public bool IsReadyForBooking =>
            !string.IsNullOrWhiteSpace(MovieName) &&
            !string.IsNullOrWhiteSpace(City) &&
            !string.IsNullOrWhiteSpace(Date) &&
            Tickets > 0;
    }

}
