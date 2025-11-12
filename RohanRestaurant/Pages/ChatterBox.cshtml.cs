using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Services.Chatbot.Clients;

namespace RohanRestaurant.Pages
{
    public class ChatterBoxModel : PageModel
    {
        private readonly IOpenAIClient _openAIClient;
        public ChatterBoxModel(IOpenAIClient openAIClient) => _openAIClient = openAIClient;

        public async Task<IActionResult> OnPostChatAsk(string message, CancellationToken ct)
        {
            if (string.IsNullOrWhiteSpace(message))
                return BadRequest("Message is empty.");

            // Etablera sessionen säkert
            HttpContext.Session.SetString("chat:initialized", "1");
            var sessionId = HttpContext.Session.Id;

            var answer = await _openAIClient.AskAsync(message, sessionId, ct);
            return new JsonResult(new { answer });
        }


        public IActionResult OnPostClose()
        {
            HttpContext.Session.SetString("chat:closing", "1"); // säkerställ session finns
            var sessionId = HttpContext.Session.Id;
            _openAIClient.Clear(sessionId);
            return new OkResult();
        }
    }
}
