namespace WhaleNet8.TelegramBot.Models;

public class TelegramCommand
{
    public string CommandType { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
    public string Sender { get; set; } = string.Empty;
    public long SenderId { get; set; }
    public int MessageId { get; set; }
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;
}
