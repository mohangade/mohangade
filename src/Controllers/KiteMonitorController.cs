using Microsoft.AspNetCore.Mvc;
using KiteMonitorAPI.Services;

namespace KiteMonitorAPI.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class KiteMonitorController : ControllerBase
    {
        private readonly KiteMonitorService _monitorService;
        private readonly ILogger<KiteMonitorController> _logger;

        public KiteMonitorController(KiteMonitorService monitorService, ILogger<KiteMonitorController> logger)
        {
            _monitorService = monitorService;
            _logger = logger;
        }

        [HttpPost("price-alert")]
        public IActionResult AddPriceAlert([FromBody] PriceAlertRequest request)
        {
            _monitorService.AddPriceAlert(request.Symbol, request.Price, request.Condition);
            return Ok(new { message = $"Price alert added for {request.Symbol}" });
        }

        [HttpPost("portfolio-monitor")]
        public IActionResult AddPortfolioMonitor([FromBody] PortfolioMonitorRequest request)
        {
            _monitorService.AddPortfolioMonitor(request.Symbol, request.StopLoss, request.Target);
            return Ok(new { message = $"Portfolio monitor added for {request.Symbol}" });
        }

        [HttpGet("price-alerts")]
        public IActionResult GetPriceAlerts()
        {
            return Ok(_monitorService.GetPriceAlerts());
        }
        [HttpGet("health")]
        public IActionResult Health()
        {
            System.Diagnostics.Debugger.Break();
            return Ok(new { status = "KiteMonitorAPI is running" });
        }

        [HttpGet("portfolio-monitors")]
        public IActionResult GetPortfolioMonitors()
        {
            return Ok(_monitorService.GetPortfolioMonitors());
        }
    }

    public class PriceAlertRequest
    {
        public string Symbol { get; set; }
        public decimal Price { get; set; }
        public string Condition { get; set; }
    }

    public class PortfolioMonitorRequest
    {
        public string Symbol { get; set; }
        public decimal? StopLoss { get; set; }
        public decimal? Target { get; set; }
    }
}