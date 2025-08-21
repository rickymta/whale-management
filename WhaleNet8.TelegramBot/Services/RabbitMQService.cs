using Newtonsoft.Json;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using System.Text;
using WhaleNet8.TelegramBot.Models;
using Prometheus;

namespace WhaleNet8.TelegramBot.Services;

public interface IRabbitMQService
{
    Task PublishCommandAsync(TelegramCommand command);
    Task StartConsumingResponsesAsync(CancellationToken cancellationToken);
    Task StopConsumingAsync();
    event Func<ResponseMessage, Task>? OnResponseReceived;
}

public class RabbitMQService : IRabbitMQService, IDisposable
{
    private readonly ILogger<RabbitMQService> _logger;
    private readonly IConfigurationService _configService;
    private IConnection? _connection;
    private IChannel? _channel;
    private bool _isConsuming = false;
    
    // Prometheus metrics
    private static readonly Counter _messagesPublished = Metrics
        .CreateCounter("rabbitmq_messages_published_total", "Total number of messages published to RabbitMQ");
    
    private static readonly Counter _messagesReceived = Metrics
        .CreateCounter("rabbitmq_messages_received_total", "Total number of messages received from RabbitMQ");

    public event Func<ResponseMessage, Task>? OnResponseReceived;

    public RabbitMQService(ILogger<RabbitMQService> logger, IConfigurationService configService)
    {
        _logger = logger;
        _configService = configService;
    }

    private async Task<IConnection> GetConnectionAsync()
    {
        if (_connection != null && _connection.IsOpen)
        {
            return _connection;
        }

        var config = await _configService.GetBotConfigurationAsync();
        if (config == null || string.IsNullOrEmpty(config.RabbitMQConnectionString))
        {
            throw new InvalidOperationException("RabbitMQ connection string is not configured");
        }

        var factory = new ConnectionFactory();
        factory.Uri = new Uri(config.RabbitMQConnectionString);
        
        _connection = await factory.CreateConnectionAsync();
        _channel = await _connection.CreateChannelAsync();

        // Declare queues
        await _channel.QueueDeclareAsync(
            queue: "telegram_commands",
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null);

        await _channel.QueueDeclareAsync(
            queue: "telegram_responses",
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null);

        _logger.LogInformation("RabbitMQ connection established");
        return _connection;
    }

    public async Task PublishCommandAsync(TelegramCommand command)
    {
        try
        {
            await GetConnectionAsync();
            
            var json = JsonConvert.SerializeObject(command);
            var body = Encoding.UTF8.GetBytes(json);

            await _channel!.BasicPublishAsync(
                exchange: "",
                routingKey: "telegram_commands",
                body: body);

            _messagesPublished.Inc();
            _logger.LogInformation("Published command to RabbitMQ: {CommandType}", command.CommandType);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error publishing command to RabbitMQ");
            throw;
        }
    }

    public async Task StartConsumingResponsesAsync(CancellationToken cancellationToken)
    {
        if (_isConsuming)
        {
            return;
        }

        try
        {
            await GetConnectionAsync();
            
            if (_channel == null)
            {
                throw new InvalidOperationException("Channel is not initialized");
            }
            
            var consumer = new AsyncEventingBasicConsumer(_channel);
            
            consumer.ReceivedAsync += async (model, ea) =>
            {
                try
                {
                    var body = ea.Body.ToArray();
                    var json = Encoding.UTF8.GetString(body);
                    var response = JsonConvert.DeserializeObject<ResponseMessage>(json);

                    if (response != null && OnResponseReceived != null)
                    {
                        await OnResponseReceived(response);
                        _messagesReceived.Inc();
                    }

                    if (_channel != null)
                    {
                        await _channel.BasicAckAsync(ea.DeliveryTag, false);
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error processing RabbitMQ response");
                    if (_channel != null)
                    {
                        await _channel.BasicNackAsync(ea.DeliveryTag, false, false);
                    }
                }
            };

            await _channel.BasicConsumeAsync(
                queue: "telegram_responses",
                autoAck: false,
                consumer: consumer);

            _isConsuming = true;
            _logger.LogInformation("Started consuming responses from RabbitMQ");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error starting RabbitMQ consumer");
            throw;
        }
    }

    public async Task StopConsumingAsync()
    {
        if (_isConsuming && _channel != null)
        {
            await _channel.CloseAsync();
            _isConsuming = false;
            _logger.LogInformation("Stopped consuming responses from RabbitMQ");
        }
    }

    public void Dispose()
    {
        _channel?.Dispose();
        _connection?.Dispose();
    }
}
