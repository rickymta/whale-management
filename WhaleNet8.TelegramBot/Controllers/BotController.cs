using Microsoft.AspNetCore.Mvc;
using WhaleNet8.TelegramBot.Services;

namespace WhaleNet8.TelegramBot.Controllers;

[ApiController]
[Route("api/[controller]")]
public class BotController : ControllerBase
{
    private readonly ILogger<BotController> _logger;
    private readonly TelegramBotWorker _botWorker;

    public BotController(
        ILogger<BotController> logger,
        TelegramBotWorker botWorker)
    {
        _logger = logger;
        _botWorker = botWorker;
    }

    [HttpPost("pause-chatbot")]
    public ActionResult PauseBot()
    {
        try
        {
            _botWorker.PauseBot();
            _logger.LogInformation("Bot paused via API");
            return Ok(new { message = "Bot paused successfully", status = "paused" });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error pausing bot");
            return StatusCode(500, "Internal server error");
        }
    }

    [HttpPost("resume-chatbot")]
    public ActionResult ResumeBot()
    {
        try
        {
            _botWorker.ResumeBot();
            _logger.LogInformation("Bot resumed via API");
            return Ok(new { message = "Bot resumed successfully", status = "running" });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error resuming bot");
            return StatusCode(500, "Internal server error");
        }
    }

    [HttpGet("status")]
    public ActionResult GetStatus()
    {
        try
        {
            var isPaused = _botWorker.IsPaused;
            return Ok(new
            {
                status = isPaused ? "paused" : "running",
                isPaused = isPaused,
                timestamp = DateTime.UtcNow
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting bot status");
            return StatusCode(500, "Internal server error");
        }
    }
}
