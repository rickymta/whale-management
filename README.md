# Whale Telegram Bot - .NET 8 WebAPI

Một ứng dụng .NET 8 WebAPI với background worker để tích hợp Telegram chatbot với RabbitMQ, logging với Elasticsearch và monitoring với Prometheus.

## Tính năng

### Core Features
- **Telegram Bot Integration**: Nhận và gửi tin nhắn trong nhóm chat Telegram
- **Command Classification**: Phân loại các lệnh từ tin nhắn người dùng
- **RabbitMQ Integration**: Gửi và nhận tin nhắn qua RabbitMQ
- **Background Worker**: Service chạy nền để xử lý bot liên tục
- **Configuration Management**: Lưu trữ cấu hình bot trong MySQL
- **Bot Control**: API endpoints để tạm dừng/tiếp tục bot

### Monitoring & Logging
- **Elasticsearch Logging**: Logging structured với Serilog + Elasticsearch
- **Prometheus Metrics**: Monitoring với Prometheus metrics
- **Health Checks**: Endpoint kiểm tra sức khỏe hệ thống
- **Swagger Documentation**: API documentation với Swagger UI

## Cấu trúc dự án

```
WhaleNet8.TelegramBot/
├── Controllers/
│   ├── ConfigurationController.cs  # API quản lý cấu hình
│   └── BotController.cs            # API điều khiển bot
├── Data/
│   └── TelegramBotDbContext.cs     # Entity Framework context
├── Models/
│   ├── BotConfiguration.cs        # Model cấu hình bot
│   ├── TelegramCommand.cs         # Model command từ Telegram
│   └── ResponseMessage.cs         # Model response message
├── Services/
│   ├── ConfigurationService.cs    # Service quản lý cấu hình
│   ├── TelegramBotService.cs      # Service xử lý Telegram bot
│   ├── RabbitMQService.cs         # Service RabbitMQ
│   └── TelegramBotWorker.cs       # Background worker service
├── appsettings.json               # Cấu hình ứng dụng
└── Program.cs                     # Entry point
```

## Yêu cầu hệ thống

- .NET 8 SDK
- MySQL Server
- RabbitMQ Server
- Elasticsearch (optional, for logging)
- Prometheus (optional, for monitoring)

## Cài đặt và chạy

### 1. Clone repository
```bash
git clone <repository-url>
cd whale-net8/WhaleNet8.TelegramBot
```

### 2. Cài đặt dependencies
```bash
dotnet restore
```

### 3. Cấu hình database
Cập nhật connection string trong `appsettings.json`:
```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=localhost;Database=WhaleTelegramBot;Uid=root;Pwd=your_password;"
  }
}
```

### 4. Chạy ứng dụng
```bash
dotnet run
```

## API Endpoints

### Configuration Management
- `GET /api/configuration` - Lấy cấu hình hiện tại
- `POST /api/configuration/update-config` - Cập nhật cấu hình bot

### Bot Control
- `POST /api/bot/pause-chatbot` - Tạm dừng bot
- `POST /api/bot/resume-chatbot` - Tiếp tục bot
- `GET /api/bot/status` - Kiểm tra trạng thái bot

### Monitoring
- `GET /health` - Health check endpoint
- `GET /metrics` - Prometheus metrics endpoint
- `GET /swagger` - Swagger UI (development only)

## Cấu hình Bot

### 1. Tạo Telegram Bot
1. Liên hệ [@BotFather](https://t.me/botfather) trên Telegram
2. Tạo bot mới với `/newbot`
3. Lấy bot token

### 2. Lấy Group Chat ID
1. Thêm bot vào group chat
2. Gửi tin nhắn trong group
3. Truy cập `https://api.telegram.org/bot<YOUR_BOT_TOKEN>/getUpdates`
4. Tìm chat id trong response

### 3. Cập nhật cấu hình qua API
```bash
POST /api/configuration/update-config
Content-Type: application/json

{
  "botToken": "YOUR_BOT_TOKEN",
  "groupChatId": -123456789,
  "rabbitMQConnectionString": "amqp://guest:guest@localhost:5672/",
  "elasticsearchUrl": "http://localhost:9200"
}
```

## Message Flow

1. **Nhận tin nhắn**: Bot nhận tin nhắn từ group chat Telegram
2. **Phân loại**: Tin nhắn được phân loại thành các loại command:
   - `/command` - Lệnh có prefix /
   - `question` - Câu hỏi (chứa từ khóa như what, how, gì, sao...)
   - `request` - Yêu cầu (chứa từ khóa như please, help, giúp...)
   - `message` - Tin nhắn thông thường
3. **Gửi RabbitMQ**: Command được gửi tới queue `telegram_commands`
4. **Nhận phản hồi**: Bot lắng nghe queue `telegram_responses`
5. **Gửi phản hồi**: Bot gửi phản hồi về group chat cho đúng người

## Prometheus Metrics

- `telegram_messages_received_total` - Số tin nhắn nhận được
- `telegram_messages_sent_total` - Số tin nhắn gửi đi  
- `telegram_commands_processed_total` - Số command đã xử lý
- `rabbitmq_messages_published_total` - Số message gửi RabbitMQ
- `rabbitmq_messages_received_total` - Số message nhận từ RabbitMQ
- `telegram_bot_worker_status` - Trạng thái worker (1=running, 0=stopped)

## Elasticsearch Logging

Logs được gửi tới Elasticsearch với format:
- Index pattern: `whale-telegram-bot-{yyyy.MM.dd}`
- Structured logging với Serilog
- Log levels: Information, Warning, Error, Fatal

## Development

### Debug mode
```bash
dotnet run --environment Development
```

### Build production
```bash
dotnet publish -c Release -o ./publish
```

## Docker Support

Tạo file `Dockerfile`:
```dockerfile
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS base
WORKDIR /app
EXPOSE 8080
EXPOSE 8081

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY ["WhaleNet8.TelegramBot.csproj", "."]
RUN dotnet restore "WhaleNet8.TelegramBot.csproj"
COPY . .
RUN dotnet build "WhaleNet8.TelegramBot.csproj" -c Release -o /app/build

FROM build AS publish
RUN dotnet publish "WhaleNet8.TelegramBot.csproj" -c Release -o /app/publish

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "WhaleNet8.TelegramBot.dll"]
```

## Troubleshooting

### Lỗi kết nối database
- Kiểm tra MySQL server đang chạy
- Kiểm tra connection string
- Kiểm tra user permissions

### Lỗi RabbitMQ
- Kiểm tra RabbitMQ server đang chạy  
- Kiểm tra connection string format
- Kiểm tra user permissions

### Bot không nhận tin nhắn
- Kiểm tra bot token
- Kiểm tra group chat ID
- Kiểm tra bot đã được thêm vào group

## License

MIT License
