namespace WhaleNet8.TelegramBot.Models;

public class ResponseMessage
{
    public long ChatId { get; set; }
    public long UserId { get; set; }
    public int ReplyToMessageId { get; set; }
    public string Content { get; set; } = string.Empty;
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;
}
