using Microsoft.SemanticKernel.ChatCompletion;
using Microsoft.SemanticKernel.Connectors.OpenAI;
using Services.Chatbot.Clients;

namespace RohanRestaurant
{
    public class Program
    {
        public static void Main(string[] args)
        {
            var builder = WebApplication.CreateBuilder(args);

            builder.Services.AddRazorPages();

            //AI
            builder.Services.AddMemoryCache();
            builder.Services.AddSession(o =>
            {
                o.IdleTimeout = TimeSpan.FromMinutes(30);
                o.Cookie.HttpOnly = true;
                o.Cookie.IsEssential = true;
            });

            var openAiApiKey =
                Environment.GetEnvironmentVariable("OPENAI_API_KEY") ??
                Environment.GetEnvironmentVariable("OpenAI-Key");

            if (string.IsNullOrWhiteSpace(openAiApiKey))
            {
                throw new InvalidOperationException(
                    "Saknar OpenAI-nyckel. Sätt 'OPENAI_API_KEY' (eller 'OpenAI-Key') i din miljö.");
            }


            // Registrera SK ChatCompletion
            builder.Services.AddSingleton<IChatCompletionService>(_ =>
                new OpenAIChatCompletionService("gpt-4o-mini", openAiApiKey));

            // Din app-klient
            builder.Services.AddScoped<IOpenAIClient, OpenAIClient>();

            var app = builder.Build();

            if (!app.Environment.IsDevelopment())
            {
                app.UseExceptionHandler("/Error");
                app.UseHsts();
            }

            app.UseHttpsRedirection();
            // (valfritt) app.UseStaticFiles();

            app.UseRouting();

            // ?? STARTA SESSION
            app.UseSession();

            app.UseAuthorization();

            // Enkel diag som testar ett minimalt anrop mot modellen
            app.MapGet("/diag/openai", async (IChatCompletionService chat) =>
            {
                try
                {
                    var history = new ChatHistory();
                    history.AddSystemMessage("You are a helpful assistant.");
                    history.AddUserMessage("Say OK.");

                    var reply = await chat.GetChatMessageContentAsync(history);
                    return Results.Ok(new { ok = true, content = reply?.Content });
                }
                catch (Exception ex)
                {
                    return Results.Problem(ex.ToString());
                }
            });

            //app.MapRazorPages();
            //app.Run();
            app.MapStaticAssets();
            app.MapRazorPages()
               .WithStaticAssets();

            app.Run();




            //var builder = WebApplication.CreateBuilder(args);

            //// Add services to the container.
            //builder.Services.AddRazorPages();

            //builder.Services.AddTransient<IChatterService, ChatterService>();

            ////ai
            //builder.Services.AddSession(); // per användare?
            //builder.Services.AddMemoryCache(); // för historik?
            //var openAiApiKey = Environment.GetEnvironmentVariable("OpenAI-Key");
            //builder.Services.AddSingleton<IChatCompletionService>(_ =>
            //    new OpenAIChatCompletionService("gpt-4o-mini", openAiApiKey));
            //builder.Services.AddScoped<IOpenAIClient, OpenAIClient>();
            ////--

            //var app = builder.Build();

            //// Configure the HTTP request pipeline.
            //if (!app.Environment.IsDevelopment())
            //{
            //    app.UseExceptionHandler("/Error");
            //    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
            //    app.UseHsts();
            //}

            //app.UseHttpsRedirection();

            //app.UseRouting();

            //app.UseAuthorization();

            //app.MapStaticAssets();
            //app.MapRazorPages()
            //   .WithStaticAssets();

            //app.Run();
        }
    }
}
