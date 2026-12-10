using System.Collections.Concurrent;
using System.Text.Json;
using System.Threading.Channels;
using Dapper;
using Microsoft.AspNetCore.SignalR;
using MySqlConnector;

namespace CleaningManagmentSystem.Services
{
    public class RealtimeNotificationService
    {
        private readonly IHubContext<NotificationHub> _hubContext;
        private readonly ILogger<RealtimeNotificationService> _logger;

        // Map userId -> list of active SSE channel writers
        private readonly ConcurrentDictionary<int, List<ChannelWriter<string>>> _sseConnections = new();

        public RealtimeNotificationService(
            IHubContext<NotificationHub> hubContext,
            ILogger<RealtimeNotificationService> logger)
        {
            _hubContext = hubContext;
            _logger = logger;
        }

        /// <summary>
        /// Registers an SSE connection for a user and returns a channel reader to stream from.
        /// </summary>
        public ChannelReader<string> RegisterSseClient(int userId, CancellationToken cancellationToken)
        {
            var channel = Channel.CreateUnbounded<string>(new UnboundedChannelOptions
            {
                SingleReader = true,
                SingleWriter = false
            });

            _sseConnections.AddOrUpdate(
                userId,
                _ => new List<ChannelWriter<string>> { channel.Writer },
                (_, list) =>
                {
                    lock (list)
                    {
                        list.Add(channel.Writer);
                    }
                    return list;
                });

            cancellationToken.Register(() =>
            {
                if (_sseConnections.TryGetValue(userId, out var list))
                {
                    lock (list)
                    {
                        list.Remove(channel.Writer);
                    }
                }
            });

            return channel.Reader;
        }

        /// <summary>
        /// Inserts notification into database and immediately broadcasts it in real-time to the target user.
        /// </summary>
        public async Task<int> CreateAndSendNotificationAsync(
            string connectionString,
            int recipientUserId,
            int? transportRequestId,
            string? requestNumber,
            string title,
            string body,
            string notificationType = "Action",
            string eventType = "job_assigned",
            object? extraData = null)
        {
            if (recipientUserId <= 0) return 0;

            int notifId = 0;
            try
            {
                using var db = new MySqlConnection(connectionString);
                await db.OpenAsync();

                notifId = await db.ExecuteScalarAsync<int>(@"
                    INSERT INTO transport_notifications
                    (recipient_user_id, transport_request_id, request_number, title, body, notification_type, is_read, created_at)
                    VALUES (@Uid, @TrId, @ReqNum, @Title, @Body, @Type, 0, NOW());
                    SELECT LAST_INSERT_ID();",
                    new
                    {
                        Uid = recipientUserId,
                        TrId = transportRequestId,
                        ReqNum = requestNumber,
                        Title = title,
                        Body = body,
                        Type = notificationType
                    });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to persist notification in DB for user {UserId}", recipientUserId);
            }

            var payload = new
            {
                id = notifId,
                transport_request_id = transportRequestId,
                transportRequestId = transportRequestId,
                request_number = requestNumber,
                requestNumber = requestNumber,
                title = title,
                body = body,
                notification_type = notificationType,
                notificationType = notificationType,
                is_read = 0,
                isRead = false,
                created_at = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ"),
                createdAt = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ"),
                event_type = eventType,
                eventType = eventType,
                extra = extraData
            };

            await BroadcastToUserAsync(recipientUserId, payload);
            return notifId;
        }

        /// <summary>
        /// Broadcasts an event payload to the user's active SSE clients and SignalR group.
        /// </summary>
        public async Task BroadcastToUserAsync(int userId, object payload)
        {
            string json = JsonSerializer.Serialize(payload, new JsonSerializerOptions
            {
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase
            });

            // 1. Send via SignalR
            try
            {
                await _hubContext.Clients.Group($"user_{userId}").SendAsync("ReceiveNotification", payload);
                await _hubContext.Clients.All.SendAsync("GlobalNotification", payload);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "SignalR broadcast failed for user {UserId}", userId);
            }

            // 2. Send via active SSE streams
            if (_sseConnections.TryGetValue(userId, out var writers))
            {
                List<ChannelWriter<string>> snapshot;
                lock (writers)
                {
                    snapshot = writers.ToList();
                }

                foreach (var writer in snapshot)
                {
                    try
                    {
                        writer.TryWrite(json);
                    }
                    catch { }
                }
            }
        }
    }
}
