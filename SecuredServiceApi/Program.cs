namespace SecuredServiceApi
{
    using Microsoft.AspNetCore.Authentication.JwtBearer;
    using Microsoft.IdentityModel.Tokens;
    using System.Text;
    using Microsoft.AspNetCore.Authorization;
    using System.Security.Claims;
    using System.Collections.Generic;
    using Microsoft.AspNetCore.Builder;
    using Microsoft.Extensions.DependencyInjection;
    using System;
    using Microsoft.Extensions.Hosting;
    using System.Linq;
    using Microsoft.AspNetCore.Http;

    public class Program
    {
        private static readonly List<ApiCallLog> CallLogs = new();
        private static readonly object CallLogsLock = new();

        public static void Main(string[] args)
        {
            var builder = WebApplication.CreateBuilder(args);

            // Add services to the container.
            builder.Services.AddControllersWithViews();

            var jwtSection = builder.Configuration.GetSection("Jwt");
            var key = jwtSection["Key"]!;
            var issuer = jwtSection["Issuer"]!;
            var audience = jwtSection["Audience"]!;
            var signingKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key));

            builder.Services.AddAuthentication(options =>
            {
                options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
                options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
            }).AddJwtBearer(options =>
            {
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidateAudience = true,
                    ValidateIssuerSigningKey = true,
                    ValidateLifetime = true,
                    ValidIssuer = issuer,
                    ValidAudience = audience,
                    IssuerSigningKey = signingKey,
                    ClockSkew = TimeSpan.FromSeconds(30)
                };
            });

            builder.Services.AddAuthorization();

            var app = builder.Build();

            // Configure the HTTP request pipeline.
            if (!app.Environment.IsDevelopment())
            {
                app.UseExceptionHandler("/Home/Error");
                // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
                app.UseHsts();
            }

            app.UseHttpsRedirection();
            app.UseStaticFiles();

            app.UseRouting();

            app.UseAuthentication();
            app.UseAuthorization();

            // Logging middleware – capture token BEFORE next for reliability
            app.Use(async (ctx, next) =>
            {
                var start = DateTimeOffset.UtcNow;
                var path = ctx.Request.Path.ToString();

                // Skip logging the log-fetching endpoint itself to reduce noise (optional: comment out to include)
                var skip = string.Equals(path, "/api/calls", StringComparison.OrdinalIgnoreCase);

                string token = null;
                Dictionary<string, string[]> claimDict = null;
                var authHeader = ctx.Request.Headers["Authorization"].FirstOrDefault();
                if (!string.IsNullOrEmpty(authHeader) && authHeader.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
                {
                    token = authHeader.Substring("Bearer ".Length).Trim();
                    try
                    {
                        var handler = new System.IdentityModel.Tokens.Jwt.JwtSecurityTokenHandler();
                        var jwt = handler.ReadJwtToken(token);
                        claimDict = jwt.Claims.GroupBy(c => c.Type).ToDictionary(g => g.Key, g => g.Select(x => x.Value).ToArray());
                    }
                    catch { /* ignore parse errors */ }
                }

                await next.Invoke();

                if (skip) return; // do not log /api/calls

                var success = ctx.Response.StatusCode < 400;
                var logEntry = new ApiCallLog
                {
                    TimeUtc = start,
                    Path = path,
                    StatusCode = ctx.Response.StatusCode,
                    Success = success,
                    Token = token,
                    Claims = claimDict
                };
                lock (CallLogsLock)
                {
                    CallLogs.Add(logEntry);
                    if (CallLogs.Count > 500) CallLogs.RemoveRange(0, CallLogs.Count - 500);
                }
            });

            // Simple secure ping
            app.MapGet("/secure/ping", [Authorize]() => Results.Ok(new { message = "pong (secure)"}));

            // Call logs fetch
            app.MapGet("/api/calls", () =>
            {
                lock (CallLogsLock)
                {
                    return Results.Json(CallLogs.OrderByDescending(c => c.TimeUtc));
                }
            });

            // US States + territories
            app.MapGet("/api/us-states", [Authorize]() => Results.Json(StaticData.USStates));
            // World countries (top/populous or representative 50)
            app.MapGet("/api/world-countries", [Authorize]() => Results.Json(StaticData.WorldCountries));
            // Rainbow colors
            app.MapGet("/api/rainbow-colors", [Authorize]() => Results.Json(StaticData.RainbowColors));
            // Languages
            app.MapGet("/api/world-languages", [Authorize]() => Results.Json(StaticData.WorldLanguages));

            app.MapControllerRoute(
                name: "default",
                pattern: "{controller=Home}/{action=Index}/{id?}");

            app.Run();
        }

        private class ApiCallLog
        {
            public DateTimeOffset TimeUtc { get; set; }
            public string Path { get; set; } = string.Empty;
            public int StatusCode { get; set; }
            public bool Success { get; set; }
            public string Token { get; set; }
            public Dictionary<string, string[]> Claims { get; set; }
        }

        private static class StaticData
        {
            // Abbrev, Name, Type (State/Territory), Capital
            public static readonly object[] USStates = new object[] {
                new { code="AL", name="Alabama", type="State", capital="Montgomery" },
                new { code="AK", name="Alaska", type="State", capital="Juneau" },
                new { code="AZ", name="Arizona", type="State", capital="Phoenix" },
                new { code="AR", name="Arkansas", type="State", capital="Little Rock" },
                new { code="CA", name="California", type="State", capital="Sacramento" },
                new { code="CO", name="Colorado", type="State", capital="Denver" },
                new { code="CT", name="Connecticut", type="State", capital="Hartford" },
                new { code="DE", name="Delaware", type="State", capital="Dover" },
                new { code="FL", name="Florida", type="State", capital="Tallahassee" },
                new { code="GA", name="Georgia", type="State", capital="Atlanta" },
                new { code="HI", name="Hawaii", type="State", capital="Honolulu" },
                new { code="ID", name="Idaho", type="State", capital="Boise" },
                new { code="IL", name="Illinois", type="State", capital="Springfield" },
                new { code="IN", name="Indiana", type="State", capital="Indianapolis" },
                new { code="IA", name="Iowa", type="State", capital="Des Moines" },
                new { code="KS", name="Kansas", type="State", capital="Topeka" },
                new { code="KY", name="Kentucky", type="State", capital="Frankfort" },
                new { code="LA", name="Louisiana", type="State", capital="Baton Rouge" },
                new { code="ME", name="Maine", type="State", capital="Augusta" },
                new { code="MD", name="Maryland", type="State", capital="Annapolis" },
                new { code="MA", name="Massachusetts", type="State", capital="Boston" },
                new { code="MI", name="Michigan", type="State", capital="Lansing" },
                new { code="MN", name="Minnesota", type="State", capital="Saint Paul" },
                new { code="MS", name="Mississippi", type="State", capital="Jackson" },
                new { code="MO", name="Missouri", type="State", capital="Jefferson City" },
                new { code="MT", name="Montana", type="State", capital="Helena" },
                new { code="NE", name="Nebraska", type="State", capital="Lincoln" },
                new { code="NV", name="Nevada", type="State", capital="Carson City" },
                new { code="NH", name="New Hampshire", type="State", capital="Concord" },
                new { code="NJ", name="New Jersey", type="State", capital="Trenton" },
                new { code="NM", name="New Mexico", type="State", capital="Santa Fe" },
                new { code="NY", name="New York", type="State", capital="Albany" },
                new { code="NC", name="North Carolina", type="State", capital="Raleigh" },
                new { code="ND", name="North Dakota", type="State", capital="Bismarck" },
                new { code="OH", name="Ohio", type="State", capital="Columbus" },
                new { code="OK", name="Oklahoma", type="State", capital="Oklahoma City" },
                new { code="OR", name="Oregon", type="State", capital="Salem" },
                new { code="PA", name="Pennsylvania", type="State", capital="Harrisburg" },
                new { code="RI", name="Rhode Island", type="State", capital="Providence" },
                new { code="SC", name="South Carolina", type="State", capital="Columbia" },
                new { code="SD", name="South Dakota", type="State", capital="Pierre" },
                new { code="TN", name="Tennessee", type="State", capital="Nashville" },
                new { code="TX", name="Texas", type="State", capital="Austin" },
                new { code="UT", name="Utah", type="State", capital="Salt Lake City" },
                new { code="VT", name="Vermont", type="State", capital="Montpelier" },
                new { code="VA", name="Virginia", type="State", capital="Richmond" },
                new { code="WA", name="Washington", type="State", capital="Olympia" },
                new { code="WV", name="West Virginia", type="State", capital="Charleston" },
                new { code="WI", name="Wisconsin", type="State", capital="Madison" },
                new { code="WY", name="Wyoming", type="State", capital="Cheyenne" },
                // Territories
                new { code="DC", name="District of Columbia", type="Federal District", capital="Washington" },
                new { code="AS", name="American Samoa", type="Territory", capital="Pago Pago" },
                new { code="GU", name="Guam", type="Territory", capital="Hagåtña" },
                new { code="MP", name="Northern Mariana Islands", type="Territory", capital="Saipan" },
                new { code="PR", name="Puerto Rico", type="Territory", capital="San Juan" },
                new { code="VI", name="U.S. Virgin Islands", type="Territory", capital="Charlotte Amalie" }
            };

            // Selected 50 countries with abbreviations and regions (not exhaustive of every possible field)
            public static readonly object[] WorldCountries = new object[] {
                new { name="United States", officialName="United States of America", iso2="US", iso3="USA", region="Americas", subRegion="Northern America" },
                new { name="Canada", officialName="Canada", iso2="CA", iso3="CAN", region="Americas", subRegion="Northern America" },
                new { name="Mexico", officialName="United Mexican States", iso2="MX", iso3="MEX", region="Americas", subRegion="Central America" },
                new { name="Brazil", officialName="Federative Republic of Brazil", iso2="BR", iso3="BRA", region="Americas", subRegion="South America" },
                new { name="Argentina", officialName="Argentine Republic", iso2="AR", iso3="ARG", region="Americas", subRegion="South America" },
                new { name="United Kingdom", officialName="United Kingdom of Great Britain and Northern Ireland", iso2="GB", iso3="GBR", region="Europe", subRegion="Northern Europe" },
                new { name="Germany", officialName="Federal Republic of Germany", iso2="DE", iso3="DEU", region="Europe", subRegion="Western Europe" },
                new { name="France", officialName="French Republic", iso2="FR", iso3="FRA", region="Europe", subRegion="Western Europe" },
                new { name="Italy", officialName="Italian Republic", iso2="IT", iso3="ITA", region="Europe", subRegion="Southern Europe" },
                new { name="Spain", officialName="Kingdom of Spain", iso2="ES", iso3="ESP", region="Europe", subRegion="Southern Europe" },
                new { name="Netherlands", officialName="Kingdom of the Netherlands", iso2="NL", iso3="NLD", region="Europe", subRegion="Western Europe" },
                new { name="Belgium", officialName="Kingdom of Belgium", iso2="BE", iso3="BEL", region="Europe", subRegion="Western Europe" },
                new { name="Switzerland", officialName="Swiss Confederation", iso2="CH", iso3="CHE", region="Europe", subRegion="Western Europe" },
                new { name="Sweden", officialName="Kingdom of Sweden", iso2="SE", iso3="SWE", region="Europe", subRegion="Northern Europe" },
                new { name="Norway", officialName="Kingdom of Norway", iso2="NO", iso3="NOR", region="Europe", subRegion="Northern Europe" },
                new { name="Denmark", officialName="Kingdom of Denmark", iso2="DK", iso3="DNK", region="Europe", subRegion="Northern Europe" },
                new { name="Finland", officialName="Republic of Finland", iso2="FI", iso3="FIN", region="Europe", subRegion="Northern Europe" },
                new { name="Poland", officialName="Republic of Poland", iso2="PL", iso3="POL", region="Europe", subRegion="Eastern Europe" },
                new { name="Czechia", officialName="Czech Republic", iso2="CZ", iso3="CZE", region="Europe", subRegion="Eastern Europe" },
                new { name="Austria", officialName="Republic of Austria", iso2="AT", iso3="AUT", region="Europe", subRegion="Western Europe" },
                new { name="Ireland", officialName="Republic of Ireland", iso2="IE", iso3="IRL", region="Europe", subRegion="Northern Europe" },
                new { name="Portugal", officialName="Portuguese Republic", iso2="PT", iso3="PRT", region="Europe", subRegion="Southern Europe" },
                new { name="Russia", officialName="Russian Federation", iso2="RU", iso3="RUS", region="Europe/Asia", subRegion="Eastern Europe" },
                new { name="China", officialName="People's Republic of China", iso2="CN", iso3="CHN", region="Asia", subRegion="Eastern Asia" },
                new { name="Japan", officialName="Japan", iso2="JP", iso3="JPN", region="Asia", subRegion="Eastern Asia" },
                new { name="South Korea", officialName="Republic of Korea", iso2="KR", iso3="KOR", region="Asia", subRegion="Eastern Asia" },
                new { name="India", officialName="Republic of India", iso2="IN", iso3="IND", region="Asia", subRegion="Southern Asia" },
                new { name="Pakistan", officialName="Islamic Republic of Pakistan", iso2="PK", iso3="PAK", region="Asia", subRegion="Southern Asia" },
                new { name="Bangladesh", officialName="People's Republic of Bangladesh", iso2="BD", iso3="BGD", region="Asia", subRegion="Southern Asia" },
                new { name="Australia", officialName="Commonwealth of Australia", iso2="AU", iso3="AUS", region="Oceania", subRegion="Australia and New Zealand" },
                new { name="New Zealand", officialName="New Zealand", iso2="NZ", iso3="NZL", region="Oceania", subRegion="Australia and New Zealand" },
                new { name="South Africa", officialName="Republic of South Africa", iso2="ZA", iso3="ZAF", region="Africa", subRegion="Southern Africa" },
                new { name="Egypt", officialName="Arab Republic of Egypt", iso2="EG", iso3="EGY", region="Africa", subRegion="Northern Africa" },
                new { name="Nigeria", officialName="Federal Republic of Nigeria", iso2="NG", iso3="NGA", region="Africa", subRegion="Western Africa" },
                new { name="Kenya", officialName="Republic of Kenya", iso2="KE", iso3="KEN", region="Africa", subRegion="Eastern Africa" },
                new { name="Ethiopia", officialName="Federal Democratic Republic of Ethiopia", iso2="ET", iso3="ETH", region="Africa", subRegion="Eastern Africa" },
                new { name="Turkey", officialName="Republic of Türkiye", iso2="TR", iso3="TUR", region="Asia/Europe", subRegion="Western Asia" },
                new { name="Saudi Arabia", officialName="Kingdom of Saudi Arabia", iso2="SA", iso3="SAU", region="Asia", subRegion="Western Asia" },
                new { name="United Arab Emirates", officialName="United Arab Emirates", iso2="AE", iso3="ARE", region="Asia", subRegion="Western Asia" },
                new { name="Israel", officialName="State of Israel", iso2="IL", iso3="ISR", region="Asia", subRegion="Western Asia" },
                new { name="Iran", officialName="Islamic Republic of Iran", iso2="IR", iso3="IRN", region="Asia", subRegion="Southern/Western Asia" },
                new { name="Indonesia", officialName="Republic of Indonesia", iso2="ID", iso3="IDN", region="Asia", subRegion="South-Eastern Asia" },
                new { name="Thailand", officialName="Kingdom of Thailand", iso2="TH", iso3="THA", region="Asia", subRegion="South-Eastern Asia" },
                new { name="Vietnam", officialName="Socialist Republic of Vietnam", iso2="VN", iso3="VNM", region="Asia", subRegion="South-Eastern Asia" },
                new { name="Philippines", officialName="Republic of the Philippines", iso2="PH", iso3="PHL", region="Asia", subRegion="South-Eastern Asia" },
                new { name="Singapore", officialName="Republic of Singapore", iso2="SG", iso3="SGP", region="Asia", subRegion="South-Eastern Asia" },
                new { name="Malaysia", officialName="Malaysia", iso2="MY", iso3="MYS", region="Asia", subRegion="South-Eastern Asia" },
                new { name="Colombia", officialName="Republic of Colombia", iso2="CO", iso3="COL", region="Americas", subRegion="South America" },
                new { name="Chile", officialName="Republic of Chile", iso2="CL", iso3="CHL", region="Americas", subRegion="South America" },
                new { name="Peru", officialName="Republic of Peru", iso2="PE", iso3="PER", region="Americas", subRegion="South America" },
                new { name="Venezuela", officialName="Bolivarian Republic of Venezuela", iso2="VE", iso3="VEN", region="Americas", subRegion="South America" }
            };

            // Traditional rainbow + extended with hex + RGB
            public static readonly object[] RainbowColors = new object[] {
                new { name="Red", hex="#FF0000", rgb="255,0,0" },
                new { name="Orange", hex="#FFA500", rgb="255,165,0" },
                new { name="Yellow", hex="#FFFF00", rgb="255,255,0" },
                new { name="Green", hex="#008000", rgb="0,128,0" },
                new { name="Blue", hex="#0000FF", rgb="0,0,255" },
                new { name="Indigo", hex="#4B0082", rgb="75,0,130" },
                new { name="Violet", hex="#EE82EE", rgb="238,130,238" },
                new { name="Cyan", hex="#00FFFF", rgb="0,255,255" },
                new { name="Magenta", hex="#FF00FF", rgb="255,0,255" },
                new { name="Pink", hex="#FFC0CB", rgb="255,192,203" }
            };

            // ISO 639-1 languages subset with direction
            public static readonly object[] WorldLanguages = new object[] {
                new { code="en", englishName="English", nativeName="English", direction="ltr" },
                new { code="es", englishName="Spanish", nativeName="Español", direction="ltr" },
                new { code="fr", englishName="French", nativeName="Français", direction="ltr" },
                new { code="de", englishName="German", nativeName="Deutsch", direction="ltr" },
                new { code="it", englishName="Italian", nativeName="Italiano", direction="ltr" },
                new { code="pt", englishName="Portuguese", nativeName="Português", direction="ltr" },
                new { code="ru", englishName="Russian", nativeName="Русский", direction="ltr" },
                new { code="zh", englishName="Chinese (Mandarin)", nativeName="中文", direction="ltr" },
                new { code="ja", englishName="Japanese", nativeName="日本語", direction="ltr" },
                new { code="ko", englishName="Korean", nativeName="한국어", direction="ltr" },
                new { code="ar", englishName="Arabic", nativeName="العربية", direction="rtl" },
                new { code="he", englishName="Hebrew", nativeName="עברית", direction="rtl" },
                new { code="fa", englishName="Persian", nativeName="فارسی", direction="rtl" },
                new { code="hi", englishName="Hindi", nativeName="हिन्दी", direction="ltr" },
                new { code="bn", englishName="Bengali", nativeName="বাংলা", direction="ltr" },
                new { code="ur", englishName="Urdu", nativeName="اردو", direction="rtl" },
                new { code="tr", englishName="Turkish", nativeName="Türkçe", direction="ltr" },
                new { code="pl", englishName="Polish", nativeName="Polski", direction="ltr" },
                new { code="sv", englishName="Swedish", nativeName="Svenska", direction="ltr" },
                new { code="fi", englishName="Finnish", nativeName="Suomi", direction="ltr" },
                new { code="no", englishName="Norwegian", nativeName="Norsk", direction="ltr" },
                new { code="da", englishName="Danish", nativeName="Dansk", direction="ltr" },
                new { code="nl", englishName="Dutch", nativeName="Nederlands", direction="ltr" },
                new { code="el", englishName="Greek", nativeName="Ελληνικά", direction="ltr" },
                new { code="cs", englishName="Czech", nativeName="Čeština", direction="ltr" },
                new { code="hu", englishName="Hungarian", nativeName="Magyar", direction="ltr" },
                new { code="ro", englishName="Romanian", nativeName="Română", direction="ltr" },
                new { code="uk", englishName="Ukrainian", nativeName="Українська", direction="ltr" },
                new { code="vi", englishName="Vietnamese", nativeName="Tiếng Việt", direction="ltr" },
                new { code="th", englishName="Thai", nativeName="ไทย", direction="ltr" },
                new { code="id", englishName="Indonesian", nativeName="Bahasa Indonesia", direction="ltr" },
                new { code="ms", englishName="Malay", nativeName="Bahasa Melayu", direction="ltr" },
                new { code="sw", englishName="Swahili", nativeName="Kiswahili", direction="ltr" },
                new { code="am", englishName="Amharic", nativeName="አማርኛ", direction="ltr" },
                new { code="zu", englishName="Zulu", nativeName="isiZulu", direction="ltr" }
            };
        }
    }
}
