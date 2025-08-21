using Microsoft.AspNetCore.Mvc;
using WhaleNet8.TelegramBot.Models;
using WhaleNet8.TelegramBot.Services;

namespace WhaleNet8.TelegramBot.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ConfigurationController : ControllerBase
{
    private readonly ILogger<ConfigurationController> _logger;
    private readonly IConfigurationService _configurationService;

    public ConfigurationController(
        ILogger<ConfigurationController> logger,
        IConfigurationService configurationService)
    {
        _logger = logger;
        _configurationService = configurationService;
    }

    [HttpGet]
    public async Task<ActionResult<BotConfiguration>> GetConfiguration()
    {
        try
        {
            var configuration = await _configurationService.GetBotConfigurationAsync();
            if (configuration == null)
            {
                return NotFound("No configuration found");
            }

            // Don't expose sensitive information
            var result = new
            {
                configuration.Id,
                BotToken = "***HIDDEN***",
                configuration.GroupChatId,
                RabbitMQConnectionString = string.IsNullOrEmpty(configuration.RabbitMQConnectionString) ? "" : "***CONFIGURED***",
                ElasticsearchUrl = string.IsNullOrEmpty(configuration.ElasticsearchUrl) ? "" : "***CONFIGURED***",
                configuration.CreatedAt,
                configuration.UpdatedAt
            };

            return Ok(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting configuration");
            return StatusCode(500, "Internal server error");
        }
    }

    [HttpPost("update-config")]
    public async Task<ActionResult> UpdateConfiguration([FromBody] BotConfiguration configuration)
    {
        try
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            await _configurationService.UpdateBotConfigurationAsync(configuration);
            _logger.LogInformation("Configuration updated via API");

            return Ok(new { message = "Configuration updated successfully" });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating configuration");
            return StatusCode(500, "Internal server error");
        }
    }
}
