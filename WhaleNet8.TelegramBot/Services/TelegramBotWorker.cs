using WhaleNet8.TelegramBot.Services;
using Prometheus;

namespace WhaleNet8.TelegramBot.Services;

public class TelegramBotWorker : BackgroundService
{
    private readonly ILogger<TelegramBotWorker> _logger;
    private readonly IServiceProvider _serviceProvider;
    private readonly IHostApplicationLifetime _applicationLifetime;
    
    private static readonly Gauge _workerStatus = Metrics
        .CreateGauge("telegram_bot_worker_status", "Status of the Telegram bot worker (1 = running, 0 = stopped)");

    private bool _isPaused = false;
    private readonly object _pauseLock = new object();

    public TelegramBotWorker(
        ILogger<TelegramBotWorker> logger,
        IServiceProvider serviceProvider,
        IHostApplicationLifetime applicationLifetime)
    {
        _logger = logger;
        _serviceProvider = serviceProvider;
        _applicationLifetime = applicationLifetime;
    }

    public void PauseBot()
    {
        lock (_pauseLock)
        {
            _isPaused = true;
            _workerStatus.Set(0);
            _logger.LogInformation("Telegram bot paused");
        }
    }

    public void ResumeBot()
    {
        lock (_pauseLock)
        {
            _isPaused = false;
            _workerStatus.Set(1);
            _logger.LogInformation("Telegram bot resumed");
        }
    }

    public bool IsPaused
    {
        get
        {
            lock (_pauseLock)
            {
                return _isPaused;
            }
        }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            _logger.LogInformation("Telegram bot worker starting...");

            using var scope = _serviceProvider.CreateScope();
            var telegramService = scope.ServiceProvider.GetRequiredService<ITelegramBotService>();
            var rabbitMQService = scope.ServiceProvider.GetRequiredService<IRabbitMQService>();

            // Start RabbitMQ consumer
            await rabbitMQService.StartConsumingResponsesAsync(stoppingToken);

            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    lock (_pauseLock)
                    {
                        if (_isPaused)
                        {
                            _logger.LogInformation("Bot is paused, waiting...");
                            Monitor.Wait(_pauseLock, TimeSpan.FromSeconds(5));
                            continue;
                        }
                    }

                    _workerStatus.Set(1);

                    // Start Telegram bot
                    await telegramService.StartReceivingAsync(stoppingToken);
                    
                    _logger.LogInformation("Telegram bot worker is running");

                    // Keep the worker alive
                    await Task.Delay(Timeout.Infinite, stoppingToken);
                }
                catch (OperationCanceledException)
                {
                    // Expected when cancellation is requested
                    break;
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error in Telegram bot worker, restarting in 30 seconds...");
                    _workerStatus.Set(0);
                    
                    try
                    {
                        await telegramService.StopReceivingAsync();
                    }
                    catch (Exception stopEx)
                    {
                        _logger.LogError(stopEx, "Error stopping Telegram service");
                    }

                    await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken);
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Expected when cancellation is requested
            _logger.LogInformation("Telegram bot worker stopping...");
        }
        catch (Exception ex)
        {
            _logger.LogCritical(ex, "Fatal error in Telegram bot worker");
            _applicationLifetime.StopApplication();
        }
        finally
        {
            _workerStatus.Set(0);
        }
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        _logger.LogInformation("Telegram bot worker stopping...");

        using var scope = _serviceProvider.CreateScope();
        var telegramService = scope.ServiceProvider.GetRequiredService<ITelegramBotService>();
        var rabbitMQService = scope.ServiceProvider.GetRequiredService<IRabbitMQService>();

        await telegramService.StopReceivingAsync();
        await rabbitMQService.StopConsumingAsync();

        await base.StopAsync(cancellationToken);
        _logger.LogInformation("Telegram bot worker stopped");
    }
}
