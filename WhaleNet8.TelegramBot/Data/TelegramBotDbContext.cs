using Microsoft.EntityFrameworkCore;
using WhaleNet8.TelegramBot.Models;

namespace WhaleNet8.TelegramBot.Data;

public class TelegramBotDbContext : DbContext
{
    public TelegramBotDbContext(DbContextOptions<TelegramBotDbContext> options) : base(options)
    {
    }

    public DbSet<BotConfiguration> BotConfigurations { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<BotConfiguration>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.BotToken).IsRequired().HasMaxLength(500);
            entity.Property(e => e.RabbitMQConnectionString).HasMaxLength(1000);
            entity.Property(e => e.ElasticsearchUrl).HasMaxLength(500);
            entity.HasIndex(e => e.Id).IsUnique();
        });
    }
}
