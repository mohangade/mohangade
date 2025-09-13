using System;
using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Text;
using Newtonsoft.Json;

namespace KiteMonitorAPI.Services
{
    public class KiteMonitorService : IHostedService // Service Implementation
    {
        private readonly ILogger<KiteMonitorService> _logger;
        private readonly ConcurrentDictionary<string, PriceAlert> _priceAlerts;
        private readonly ConcurrentDictionary<string, PortfolioMonitor> _portfolioMonitors;
        private readonly IConfiguration _configuration;
        private ClientWebSocket _webSocket;
        private bool _isRunning;

        public KiteMonitorService(ILogger<KiteMonitorService> logger, IConfiguration configuration)
        {
            _logger = logger;
            _configuration = configuration;
            _priceAlerts = new ConcurrentDictionary<string, PriceAlert>();
            _portfolioMonitors = new ConcurrentDictionary<string, PortfolioMonitor>();
        }

        public Task StartAsync(CancellationToken cancellationToken)
        {
            _isRunning = true;
            _ = StartMonitoringAsync(cancellationToken);
            return Task.CompletedTask;
        }

        public async Task StopAsync(CancellationToken cancellationToken)
        {
            _isRunning = false;
            if (_webSocket?.State == WebSocketState.Open)
            {
                await _webSocket.CloseAsync(WebSocketCloseStatus.NormalClosure, "Service stopping", cancellationToken);
            }
        }

        public void AddPriceAlert(string symbol, decimal price, string condition = "<")
        {
            _priceAlerts.TryAdd(symbol, new PriceAlert
            {
                Symbol = symbol,
                Price = price,
                Condition = condition,
                Triggered = false
            });
            _logger.LogInformation($"Added price alert for {symbol} {condition} {price}");
        }

        public void AddPortfolioMonitor(string symbol, decimal? stopLoss = null, decimal? target = null)
        {
            _portfolioMonitors.TryAdd(symbol, new PortfolioMonitor
            {
                Symbol = symbol,
                StopLoss = stopLoss,
                Target = target,
                Triggered = false
            });
            _logger.LogInformation($"Added portfolio monitor for {symbol}");
        }

        public IEnumerable<PriceAlert> GetPriceAlerts()
        {
            return _priceAlerts.Values;
        }

        public IEnumerable<PortfolioMonitor> GetPortfolioMonitors()
        {
            return _portfolioMonitors.Values;
        }

        private async Task StartMonitoringAsync(CancellationToken cancellationToken)
        {
            while (_isRunning)
            {
                try
                {
                    await ConnectWebSocketAsync(cancellationToken);
                    await MonitorWebSocketAsync(cancellationToken);
                }
                catch (Exception ex)
                {
                    _logger.LogError($"Error in monitoring: {ex.Message}");
                    await Task.Delay(5000, cancellationToken); // Wait before reconnecting
                }
            }
        }

        private async Task ConnectWebSocketAsync(CancellationToken cancellationToken)
        {
            _webSocket = new ClientWebSocket();
            var apiKey = _configuration["KiteSettings:ApiKey"];
            var accessToken = _configuration["KiteSettings:AccessToken"];

            _webSocket.Options.SetRequestHeader("X-Kite-Version", "3");
            _webSocket.Options.SetRequestHeader("Authorization", $"token {apiKey}:{accessToken}");

            await _webSocket.ConnectAsync(new Uri("wss://mcp.kite.trade/sse"), cancellationToken);
            _logger.LogInformation("Connected to Kite MCP server");
        }

        private async Task MonitorWebSocketAsync(CancellationToken cancellationToken)
        {
            var buffer = new byte[1024 * 4];
            while (_webSocket.State == WebSocketState.Open && !cancellationToken.IsCancellationRequested)
            {
                var result = await _webSocket.ReceiveAsync(new ArraySegment<byte>(buffer), cancellationToken);
                if (result.MessageType == WebSocketMessageType.Text)
                {
                    var message = Encoding.UTF8.GetString(buffer, 0, result.Count);
                    await ProcessMessageAsync(message);
                }
            }
        }

        private async Task ProcessMessageAsync(string message)
        {
            var data = JsonConvert.DeserializeObject<dynamic>(message);
            await CheckAlertsAsync(data);
            await MonitorPortfolioAsync();
        }

        private async Task CheckAlertsAsync(dynamic data)
        {
            if (data?.type == "tick")
            {
                foreach (var alert in _priceAlerts.Values.Where(a => !a.Triggered))
                {
                    decimal currentPrice = data.data.ltp;
                    bool isTriggered = alert.Condition switch
                    {
                        "<" => currentPrice < alert.Price,
                        ">" => currentPrice > alert.Price,
                        "=" => Math.Abs(currentPrice - alert.Price) < 0.01m,
                        _ => false
                    };

                    if (isTriggered)
                    {
                        alert.Triggered = true;
                        alert.TriggeredAt = DateTime.UtcNow;
                        _logger.LogInformation($"Price alert triggered for {alert.Symbol} at {currentPrice}");
                    }
                }
            }
        }

        private async Task MonitorPortfolioAsync()
        {
            foreach (var monitor in _portfolioMonitors.Values.Where(m => !m.Triggered))
            {
                // Here you would typically get the current position and P&L
                // For now, we'll just log that we're monitoring
                _logger.LogInformation($"Monitoring portfolio for {monitor.Symbol}");
                await Task.Delay(1000); // Add a small delay to prevent excessive logging
            }
        }
    }

    public class PriceAlert
    {
        public string Symbol { get; set; }
        public decimal Price { get; set; }
        public string Condition { get; set; }
        public bool Triggered { get; set; }
        public DateTime? TriggeredAt { get; set; }
    }

    public class PortfolioMonitor
    {
        public string Symbol { get; set; }
        public decimal? StopLoss { get; set; }
        public decimal? Target { get; set; }
        public bool Triggered { get; set; }
        public DateTime? TriggeredAt { get; set; }
    }
}