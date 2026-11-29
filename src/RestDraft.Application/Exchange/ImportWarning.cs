namespace RestDraft.Application.Exchange;

// Something in the file that RestDraft could not keep. Path names the item, such as "Ollama / Prompt".
// IsAboutAuthentication marks a warning that matters only when the import adds the authentication.
public sealed record ImportWarning(string Message, string? Path = null, bool IsAboutAuthentication = false);
