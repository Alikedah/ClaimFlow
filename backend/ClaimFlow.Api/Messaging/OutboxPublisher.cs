using ClaimFlow.Api.Data;
using Confluent.Kafka;
using Microsoft.EntityFrameworkCore;

namespace ClaimFlow.Api.Messaging;

public sealed class OutboxPublisher(IServiceScopeFactory scopes, IProducer<string, string> producer,
    ILogger<OutboxPublisher> logger) : BackgroundService
{
    public const string Topic = "claimflow.claim-events.v1";

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                if (await PublishNextAsync(stoppingToken))
                {
                    continue;
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception error)
            {
                logger.LogWarning("Outbox iteration failed ({ErrorType}); will retry.", error.GetType().Name);
            }

            await Task.Delay(TimeSpan.FromSeconds(1), stoppingToken);
        }
    }

    private async Task<bool> PublishNextAsync(CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ClaimFlowDbContext>();
        var entry = await db.Outbox.Where(message => message.PublishedAt == null)
            .OrderBy(message => message.CreatedAt).ThenBy(message => message.Id).FirstOrDefaultAsync(ct);
        if (entry is null || entry.NextAttemptAt > DateTime.UtcNow)
        {
            return false;
        }

        try
        {
            var delivery = await producer.ProduceAsync(Topic, new Message<string, string>
            {
                Key = entry.ClaimId.ToString(), Value = entry.Payload
            }, ct);
            if (delivery.Status != PersistenceStatus.Persisted)
            {
                ScheduleRetry(entry, "NotPersisted");
            }
            else
            {
                entry.PublishedAt = DateTime.UtcNow;
                entry.NextAttemptAt = null;
            }
        }
        catch (ProduceException<string, string> error)
        {
            ScheduleRetry(entry, error.Error.Code.ToString());
        }

        await db.SaveChangesAsync(ct);
        return entry.PublishedAt.HasValue;
    }

    private void ScheduleRetry(Claims.OutboxMessage entry, string code)
    {
        entry.Attempts = Math.Min(entry.Attempts + 1, 30);
        entry.NextAttemptAt = DateTime.UtcNow.AddSeconds(Math.Min(60, 1 << Math.Min(entry.Attempts, 6)));
        logger.LogWarning("Outbox event {EventId} was not acknowledged ({Code}); will retry.", entry.Id, code);
    }
}
