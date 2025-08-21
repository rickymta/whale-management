using System.ComponentModel.DataAnnotations;

namespace WhaleNet8.TelegramBot.Models;

public class BotConfiguration
{
    [Key]
    public int Id { get; set; }
    
    [Required]
    public string BotToken { get; set; } = string.Empty;
    
    [Required]
    public long GroupChatId { get; set; }
    
    public string RabbitMQConnectionString { get; set; } = string.Empty;
    
    public string ElasticsearchUrl { get; set; } = string.Empty;
    
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
