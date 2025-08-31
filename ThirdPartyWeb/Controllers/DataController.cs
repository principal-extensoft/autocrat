using Microsoft.AspNetCore.Mvc;
using System.Collections.Generic;
using System.Threading.Tasks;
using ThirdPartyWeb.Services;

namespace ThirdPartyWeb.Controllers
{
    public class DataController : Controller
    {
        private readonly SecuredServiceClient _client;
        public DataController(SecuredServiceClient client)
        {
            _client = client;
        }

        public async Task<IActionResult> USStates()
        {
            var data = await _client.GetUSStatesAsync() ?? new();
            return View(data);
        }

        public async Task<IActionResult> WorldCountries()
        {
            var data = await _client.GetWorldCountriesAsync() ?? new();
            return View(data);
        }

        public async Task<IActionResult> WorldLanguages()
        {
            var data = await _client.GetWorldLanguagesAsync() ?? new();
            return View(data);
        }

        public async Task<IActionResult> RainbowColors()
        {
            var data = await _client.GetRainbowColorsAsync() ?? new();
            return View(data);
        }

        public IActionResult Animals()
        {
            // Static in-app data to demonstrate no SecuredServiceApi call occurs.
            var pairs = new List<AnimalPair>
            {
                new("Lion","Lioness","Panthera leo","Mammal","Carnivore"),
                new("Tiger","Tigress","Panthera tigris","Mammal","Carnivore"),
                new("Wolf","She-wolf","Canis lupus","Mammal","Carnivore"),
                new("Elephant (Bull)","Elephant (Cow)","Loxodonta africana","Mammal","Herbivore"),
                new("Horse (Stallion)","Horse (Mare)","Equus ferus caballus","Mammal","Herbivore"),
                new("Rooster","Hen","Gallus gallus domesticus","Bird","Omnivore"),
                new("Drake","Duck","Anas platyrhynchos","Bird","Omnivore"),
                new("Gander","Goose","Anser anser","Bird","Herbivore"),
                new("Ram","Ewe","Ovis aries","Mammal","Herbivore"),
                new("Buck (Goat)","Doe (Goat)","Capra aegagrus hircus","Mammal","Herbivore"),
                new("Buck (Deer)","Doe (Deer)","Odocoileus virginianus","Mammal","Herbivore"),
                new("Bull (Cow)","Cow","Bos taurus","Mammal","Herbivore"),
                new("Boar","Sow","Sus scrofa domesticus","Mammal","Omnivore"),
                new("Billy (Rabbit)","Doe (Rabbit)","Oryctolagus cuniculus","Mammal","Herbivore"),
                new("Dog","Bitch","Canis lupus familiaris","Mammal","Carnivore"),
                new("Tom (Cat)","Queen (Cat)","Felis catus","Mammal","Carnivore"),
                new("Peacock","Peahen","Pavo cristatus","Bird","Omnivore"),
                new("Turkey (Tom)","Turkey (Hen)","Meleagris gallopavo","Bird","Omnivore"),
                new("Buck (Rabbit)","Doe (Rabbit)","Oryctolagus cuniculus","Mammal","Herbivore"),
                new("Male Frog","Female Frog","Lithobates catesbeianus","Amphibian","Carnivore"),
                new("Ram (Bighorn)","Ewe (Bighorn)","Ovis canadensis","Mammal","Herbivore"),
            };
            return View(pairs);
        }

        public record AnimalPair(string Male, string Female, string ScientificName, string Class, string Diet);
    }
}
