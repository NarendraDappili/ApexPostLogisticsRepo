using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using ApexPost.Courier.Models;
using Newtonsoft.Json;

namespace ApexPost.Courier.Services
{
    /// <summary>Loads today's deliveries from the JSON file embedded in the app.</summary>
    public static class DeliveryStore
    {
        private const string ResourceName = "ApexPost.Courier.Data.deliveries.json";

        public static async Task<List<Delivery>> LoadTodayAsync()
        {
            // Simulate a slow network so the loading dialog is visible.
            await Task.Delay(800);

            var assembly = typeof(DeliveryStore).GetTypeInfo().Assembly;
            using (var stream = assembly.GetManifestResourceStream(ResourceName))
            using (var reader = new StreamReader(stream))
            {
                var json = await reader.ReadToEndAsync();
                return JsonConvert.DeserializeObject<List<Delivery>>(json);
            }
        }
    }
}
