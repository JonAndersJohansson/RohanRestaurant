namespace Services.Chatbot.Clients
{
    public interface IOpenAIClient
    {
        Task<string> AskAsync(string userMessage, string sessionId, CancellationToken ct = default);
        void Clear(string sessionId);
    }
}
