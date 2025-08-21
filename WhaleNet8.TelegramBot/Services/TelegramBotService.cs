using Telegram.Bot;
using Telegram.Bot.Exceptions;
using Telegram.Bot.Polling;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;
using WhaleNet8.TelegramBot.Models;
using System.Text.RegularExpressions;
using Prometheus;

namespace WhaleNet8.TelegramBot.Services;

public interface ITelegramBotService
{
    Task StartReceivingAsync(CancellationToken cancellationToken);
    Task StopReceivingAsync();
    Task SendResponseAsync(ResponseMessage response);
}

public class TelegramBotService : ITelegramBotService
{
    private readonly ILogger<TelegramBotService> _logger;
    private readonly IConfigurationService _configService;
    private readonly IRabbitMQService _rabbitMQService;
    private TelegramBotClient? _botClient;
    private CancellationTokenSource? _cancellationTokenSource;

    // Prometheus metrics
    private static readonly Counter _messagesReceived = Metrics
        .CreateCounter("telegram_messages_received_total", "Total number of messages received from Telegram");
    
    private static readonly Counter _messagesSent = Metrics
        .CreateCounter("telegram_messages_sent_total", "Total number of messages sent to Telegram");

    private static readonly Counter _commandsProcessed = Metrics
        .CreateCounter("telegram_commands_processed_total", "Total number of commands processed", new[] { "command_type" });

    public TelegramBotService(
        ILogger<TelegramBotService> logger,
        IConfigurationService configService,
        IRabbitMQService rabbitMQService)
    {
        _logger = logger;
        _configService = configService;
        _rabbitMQService = rabbitMQService;
        
        _rabbitMQService.OnResponseReceived += HandleResponseMessage;
    }

    public async Task StartReceivingAsync(CancellationToken cancellationToken)
    {
        var config = await _configService.GetBotConfigurationAsync();
        if (config == null || string.IsNullOrEmpty(config.BotToken))
        {
            throw new InvalidOperationException("Bot token is not configured");
        }

        _botClient = new TelegramBotClient(config.BotToken);
        _cancellationTokenSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

        var receiverOptions = new ReceiverOptions()
        {
            AllowedUpdates = Array.Empty<UpdateType>() // receive all update types
        };

        _botClient.StartReceiving(
            HandleUpdateAsync,
            HandlePollingErrorAsync,
            receiverOptions,
            _cancellationTokenSource.Token
        );

        var me = await _botClient.GetMe(_cancellationTokenSource.Token);
        _logger.LogInformation("Telegram bot {BotName} started receiving messages", me.FirstName);
    }

    public Task StopReceivingAsync()
    {
        if (_cancellationTokenSource != null)
        {
            _cancellationTokenSource.Cancel();
            _logger.LogInformation("Telegram bot stopped receiving messages");
        }
        return Task.CompletedTask;
    }

    private async Task HandleUpdateAsync(ITelegramBotClient botClient, Update update, CancellationToken cancellationToken)
    {
        try
        {
            if (update.Message is not { } message)
                return;

            var config = await _configService.GetBotConfigurationAsync();
            if (config == null)
                return;

            // Only process messages from the configured group chat
            if (message.Chat.Id != config.GroupChatId)
                return;

            _messagesReceived.Inc();

            if (message.Text is not { } messageText)
                return;

            var telegramCommand = ClassifyMessage(message, messageText);
            
            if (telegramCommand != null)
            {
                await _rabbitMQService.PublishCommandAsync(telegramCommand);
                _commandsProcessed.WithLabels(telegramCommand.CommandType).Inc();
                _logger.LogInformation("Processed command: {CommandType} from {Sender}", 
                    telegramCommand.CommandType, telegramCommand.Sender);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error handling Telegram update");
        }
    }

    private TelegramCommand? ClassifyMessage(Message message, string messageText)
    {
        // Basic command classification logic
        var commandType = "unknown";
        var content = messageText;

        if (messageText.StartsWith('/'))
        {
            var parts = messageText.Split(' ', 2);
            commandType = parts[0].Substring(1); // Remove '/' prefix
            content = parts.Length > 1 ? parts[1] : string.Empty;
        }
        else if (ContainsQuestionWords(messageText))
        {
            commandType = "question";
        }
        else if (ContainsRequestWords(messageText))
        {
            commandType = "request";
        }
        else
        {
            commandType = "message";
        }

        return new TelegramCommand
        {
            CommandType = commandType,
            Content = content,
            Sender = GetSenderName(message),
            SenderId = message.From?.Id ?? 0,
            MessageId = message.MessageId,
            Timestamp = DateTime.UtcNow
        };
    }

    private bool ContainsQuestionWords(string text)
    {
        var questionWords = new[] { "what", "how", "when", "where", "why", "who", "which", "gì", "sao", "tại sao", "như thế nào", "khi nào", "ở đâu" };
        return questionWords.Any(word => text.ToLower().Contains(word));
    }

    private bool ContainsRequestWords(string text)
    {
        var requestWords = new[] { "please", "can you", "could you", "help", "assist", "làm giúp", "giúp đỡ", "xin", "vui lòng" };
        return requestWords.Any(word => text.ToLower().Contains(word));
    }

    private string GetSenderName(Message message)
    {
        if (message.From == null)
            return "Unknown";

        var name = message.From.FirstName;
        if (!string.IsNullOrEmpty(message.From.LastName))
        {
            name += " " + message.From.LastName;
        }

        if (!string.IsNullOrEmpty(message.From.Username))
        {
            name += $" (@{message.From.Username})";
        }

        return name;
    }

    private async Task HandleResponseMessage(ResponseMessage response)
    {
        try
        {
            await SendResponseAsync(response);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error handling response message");
        }
    }

    public async Task SendResponseAsync(ResponseMessage response)
    {
        if (_botClient == null)
        {
            _logger.LogWarning("Bot client is not initialized");
            return;
        }

        try
        {
            var message = await _botClient.SendMessage(
                chatId: response.ChatId,
                text: response.Content);

            _messagesSent.Inc();
            _logger.LogInformation("Sent response to user {UserId} in chat {ChatId}", response.UserId, response.ChatId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error sending response to Telegram");
            throw;
        }
    }

    private Task HandlePollingErrorAsync(ITelegramBotClient botClient, Exception exception, CancellationToken cancellationToken)
    {
        var errorMessage = exception switch
        {
            ApiRequestException apiRequestException
                => $"Telegram API Error:\n[{apiRequestException.ErrorCode}]\n{apiRequestException.Message}",
            _ => exception.ToString()
        };

        _logger.LogError(exception, "Telegram polling error: {ErrorMessage}", errorMessage);
        return Task.CompletedTask;
    }
}
