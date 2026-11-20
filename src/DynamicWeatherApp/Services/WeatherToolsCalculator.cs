namespace DynamicWeatherApp.Services;

public record FeelsLikeResult(double ApparentTempC, string Mode, string RiskLevel, string Advice);
public record UvSafetyResult(string RiskCategory, int SafeMinutes, string RecommendedSpf, string Advice);
public record DewPointResult(double DewPointC, string ComfortLevel, string IndoorAdvice);
public record OutfitPlanResult(int OutdoorScore, string Summary, List<string> Layers, List<string> GearChecklist);

public static class WeatherToolsCalculator
{
    public static double CelsiusToFahrenheit(double c) => Math.Round(c * 9.0 / 5.0 + 32.0, 1);
    public static double FahrenheitToCelsius(double f) => Math.Round((f - 32.0) * 5.0 / 9.0, 1);
    public static double CelsiusToKelvin(double c) => Math.Round(c + 273.15, 2);

    public static double KmhToMph(double kmh) => Math.Round(kmh * 0.621371, 1);
    public static double KmhToMs(double kmh) => Math.Round(kmh / 3.6, 2);
    public static double KmhToKnots(double kmh) => Math.Round(kmh * 0.539957, 1);

    public static double HpaToInHg(double hpa) => Math.Round(hpa * 0.02953, 2);
    public static double HpaToMmHg(double hpa) => Math.Round(hpa * 0.750062, 1);

    public static double MmToInches(double mm) => Math.Round(mm / 25.4, 2);

    public static string WindDirectionCompass(int degrees)
    {
        var dirs = new[] { "N", "NE", "E", "SE", "S", "SW", "W", "NW" };
        var idx = (int)Math.Round(((degrees % 360) + 360) % 360 / 45.0) % 8;
        return dirs[idx];
    }

    public static FeelsLikeResult CalculateFeelsLike(double tempC, double humidityPercent, double windKmh)
    {
        var rh = Math.Clamp(humidityPercent, 0, 100);
        var wind = Math.Max(0, windKmh);

        // Wind chill applies when temp <= 10°C and wind >= 4.8 km/h
        if (tempC <= 10.0 && wind >= 4.8)
        {
            var wc = 13.12 + 0.6215 * tempC - 11.37 * Math.Pow(wind, 0.16) + 0.3965 * tempC * Math.Pow(wind, 0.16);
            wc = Math.Round(wc, 1);
            var (risk, advice) = wc switch
            {
                <= -25 => ("Extreme Cold", "Exposed skin can freeze in minutes. Wear full thermal insulation and windproof outerwear."),
                <= -10 => ("High Wind Chill", "Risk of frostbite on prolonged exposure. Wear gloves, hat, and scarf."),
                <= 0 => ("Cold & Brisk", "Chilly wind bite. Layer up with a wind-resistant jacket."),
                _ => ("Cool", "Light jacket recommended to block the breeze.")
            };
            return new FeelsLikeResult(wc, "Wind Chill", risk, advice);
        }

        // NOAA Heat Index applies when temp >= 26.7°C (80°F) and RH >= 40%
        if (tempC >= 26.7 && rh >= 40)
        {
            var tf = tempC * 9.0 / 5.0 + 32.0;
            var hiF = -42.379 + 2.04901523 * tf + 10.14333127 * rh
                      - 0.22475541 * tf * rh - 0.00683783 * tf * tf
                      - 0.05481717 * rh * rh + 0.00122874 * tf * tf * rh
                      + 0.00085282 * tf * rh * rh - 0.00000199 * tf * tf * rh * rh;
            var hiC = Math.Round((hiF - 32.0) * 5.0 / 9.0, 1);

            var (risk, advice) = hiC switch
            {
                >= 41 => ("Danger", "Heat exhaustion likely; heat stroke possible. Stay in cooled spaces and hydrate aggressively."),
                >= 33 => ("Extreme Caution", "Heat cramps and exhaustion possible with prolonged outdoor activity. Take frequent shade breaks."),
                >= 27 => ("Caution", "Fatigue possible with prolonged exposure. Drink water regularly."),
                _ => ("Comfortable", "Warm but manageable conditions.")
            };
            return new FeelsLikeResult(hiC, "Heat Index", risk, advice);
        }

        return new FeelsLikeResult(Math.Round(tempC, 1), "Neutral", "Comfortable", "Temperature is in the neutral comfort band with minimal heat or wind-chill distortion.");
    }

    public static DewPointResult CalculateDewPoint(double tempC, double humidityPercent)
    {
        var rh = Math.Clamp(humidityPercent, 1, 100);
        const double a = 17.625;
        const double b = 243.04;
        var gamma = Math.Log(rh / 100.0) + (a * tempC) / (b + tempC);
        var dewPoint = Math.Round((b * gamma) / (a - gamma), 1);

        var (comfort, advice) = dewPoint switch
        {
            < 10 => ("Dry & Crisp", "Air feels dry. Consider a humidifier indoors if air feels static or parched."),
            < 16 => ("Comfortable", "Ideal outdoor and indoor moisture balance. Great window-open ventilation weather."),
            < 19 => ("Slightly Humid", "Noticeable moisture in the air; ceiling fans keep indoor spaces pleasant."),
            < 22 => ("Muggy", "Sticky feel outdoors. Use air conditioning or a dehumidifier indoors."),
            < 24 => ("Very Humid", "Sweat evaporates slowly. Limit intense outdoor workouts and dehumidify indoors."),
            _ => ("Oppressive", "Tropical-level moisture load. Keep indoor cooling active and stay hydrated.")
        };

        return new DewPointResult(dewPoint, comfort, advice);
    }

    public static UvSafetyResult CalculateUvSafety(double uvIndex, int fitzpatrickSkinType)
    {
        var uv = Math.Max(0, uvIndex);
        var skin = Math.Clamp(fitzpatrickSkinType, 1, 6);

        if (uv < 0.5)
        {
            return new UvSafetyResult("Minimal", 180, "None needed", "UV radiation is negligible right now (night or very low sun angle).");
        }

        // Standard baseline minimal erythemal dose multiplier by Fitzpatrick skin type (I-VI)
        var skinFactor = skin switch
        {
            1 => 2.5,
            2 => 3.5,
            3 => 5.0,
            4 => 7.0,
            5 => 10.0,
            _ => 15.0
        };

        var safeMinutes = Math.Clamp((int)Math.Round((200.0 * skinFactor) / (3.0 * uv)), 5, 180);

        var (category, spf, advice) = uv switch
        {
            < 3 => ("Low", "SPF 15+", "Low burn risk. Sunglasses recommended on bright surfaces."),
            < 6 => ("Moderate", "SPF 30+", "Apply broad-spectrum sunscreen and seek shade near solar noon."),
            < 8 => ("High", "SPF 30–50", "Unprotected skin burns quickly. Wear hat, sunglasses, and reapply sunscreen every 2 hours."),
            < 11 => ("Very High", "SPF 50+", "Extra protection required. Minimize direct sun between 10:00 and 16:00."),
            _ => ("Extreme", "SPF 50+ & UPF Clothing", "Skin can burn in minutes. Avoid direct midday sun whenever possible.")
        };

        return new UvSafetyResult(category, safeMinutes, spf, advice);
    }

    public static OutfitPlanResult BuildOutfitPlan(double tempC, int rainProb, double windKmh, double uvIndex)
    {
        var layers = new List<string>();
        var gear = new List<string>();
        var score = 100;

        if (tempC >= 30)
        {
            layers.Add("Breathable cotton or linen tee");
            layers.Add("Light shorts or airy trousers");
            score -= 15;
        }
        else if (tempC >= 22)
        {
            layers.Add("Light short-sleeve top");
            layers.Add("Comfortable chinos or casual pants");
        }
        else if (tempC >= 14)
        {
            layers.Add("Long-sleeve shirt or light knit");
            layers.Add("Light jacket or overshirt for breeze");
            score -= 5;
        }
        else if (tempC >= 5)
        {
            layers.Add("Thermal or mid-weight sweater");
            layers.Add("Insulated coat or trench");
            score -= 15;
        }
        else
        {
            layers.Add("Thermal base layer + fleece mid-layer");
            layers.Add("Heavy winter parka, gloves & beanie");
            score -= 30;
        }

        if (rainProb >= 60)
        {
            gear.Add("Compact umbrella or waterproof shell");
            gear.Add("Water-resistant footwear");
            score -= 30;
        }
        else if (rainProb >= 30)
        {
            gear.Add("Packable umbrella just in case");
            score -= 10;
        }

        if (windKmh >= 30)
        {
            gear.Add("Windbreaker outer layer (gusty conditions)");
            score -= 15;
        }

        if (uvIndex >= 6)
        {
            gear.Add("UV400 sunglasses + SPF 50 sunscreen");
            gear.Add("Cap or sun hat");
            score -= 10;
        }
        else if (uvIndex >= 3)
        {
            gear.Add("Sunglasses & light SPF 30");
        }

        if (tempC >= 28)
        {
            gear.Add("Insulated water bottle (stay hydrated)");
        }

        if (gear.Count == 0)
        {
            gear.Add("No special weather gear needed — enjoy the outdoors!");
        }

        score = Math.Clamp(score, 10, 100);
        var summary = score switch
        {
            >= 80 => "Prime outdoor & commute conditions.",
            >= 60 => "Good conditions with minor weather prep.",
            >= 40 => "Fair — pack weather gear before heading out.",
            _ => "Challenging outdoor conditions — plan indoor alternatives if possible."
        };

        return new OutfitPlanResult(score, summary, layers, gear);
    }
}
