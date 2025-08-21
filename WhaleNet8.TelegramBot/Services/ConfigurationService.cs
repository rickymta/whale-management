using Microsoft.EntityFrameworkCore;
using WhaleNet8.TelegramBot.Data;
using WhaleNet8.TelegramBot.Models;

namespace WhaleNet8.TelegramBot.Services;

public interface IConfigurationService
{
    Task<BotConfiguration?> GetBotConfigurationAsync();
    Task UpdateBotConfigurationAsync(BotConfiguration configuration);
}

public class ConfigurationService : IConfigurationService
{
    private readonly TelegramBotDbContext _context;
    private readonly ILogger<ConfigurationService> _logger;
    private BotConfiguration? _cachedConfiguration;
    private readonly object _lock = new object();

    public ConfigurationService(TelegramBotDbContext context, ILogger<ConfigurationService> logger)
    {
        _context = context;
        _logger = logger;
    }

    public async Task<BotConfiguration?> GetBotConfigurationAsync()
    {
        lock (_lock)
        {
            if (_cachedConfiguration != null)
            {
                return _cachedConfiguration;
            }
        }

        try
        {
            var config = await _context.BotConfigurations.FirstOrDefaultAsync();
            
            lock (_lock)
            {
                _cachedConfiguration = config;
            }

            _logger.LogInformation("Bot configuration loaded from database");
            return config;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error loading bot configuration from database");
            return null;
        }
    }

    public async Task UpdateBotConfigurationAsync(BotConfiguration configuration)
    {
        try
        {
            var existingConfig = await _context.BotConfigurations.FirstOrDefaultAsync();
            
            if (existingConfig != null)
            {
                existingConfig.BotToken = configuration.BotToken;
                existingConfig.GroupChatId = configuration.GroupChatId;
                existingConfig.RabbitMQConnectionString = configuration.RabbitMQConnectionString;
                existingConfig.ElasticsearchUrl = configuration.ElasticsearchUrl;
                existingConfig.UpdatedAt = DateTime.UtcNow;
                
                _context.BotConfigurations.Update(existingConfig);
            }
            else
            {
                _context.BotConfigurations.Add(configuration);
            }

            await _context.SaveChangesAsync();

            lock (_lock)
            {
                _cachedConfiguration = configuration;
            }

            _logger.LogInformation("Bot configuration updated successfully");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating bot configuration");
            throw;
        }
    }
}
