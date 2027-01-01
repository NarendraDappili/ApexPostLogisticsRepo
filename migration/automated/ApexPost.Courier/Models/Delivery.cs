using System;
using Newtonsoft.Json;

namespace ApexPost.Courier.Models
{
    public class Delivery
    {
        [JsonProperty("trackingNumber")]
        public string TrackingNumber { get; set; }

        [JsonProperty("recipientName")]
        public string RecipientName { get; set; }

        [JsonProperty("address")]
        public string Address { get; set; }

        [JsonProperty("city")]
        public string City { get; set; }

        [JsonProperty("weightKg")]
        public double WeightKg { get; set; }

        [JsonProperty("status")]
        public string Status { get; set; }

        [JsonProperty("dueBy")]
        public DateTime DueBy { get; set; }

        [JsonIgnore]
        public bool IsDelivered => Status == "Delivered";
    }
}
