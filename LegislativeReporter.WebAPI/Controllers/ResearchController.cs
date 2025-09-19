using LegislativeReporter.Common.Interfaces;
using LegislativeReporter.Common.Models;
using LegislativeReporter.Common.Services;
using LegislativeReporter.WebAPI.Models;
using Microsoft.AspNetCore.Mvc;

namespace LegislativeReporter.WebAPI.Controllers
{
    [ApiController]
    [Route("[controller]")]
    public class ResearchController : ControllerBase
    {
       

        private readonly ILogger<ResearchController> _logger;
        private readonly ILegislativeReportingService _legislativeReportingService;

        public ResearchController(ILegislativeReportingService legislativeReportingService, ILogger<ResearchController> logger)
        {
            _legislativeReportingService = legislativeReportingService;
            _logger = logger;
        }

        [HttpPost("bills/search")]
        [ProducesResponseType(typeof(ResearchStartResponse), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(string), StatusCodes.Status400BadRequest)]
        public IActionResult SearchBills([FromBody] ResearchRequest request)
        {
            // Basic validation for trusted internal environment
            if (request == null)
            {
                return BadRequest("Request body is required.");
            }

            if (string.IsNullOrWhiteSpace(request.Query))
            {
                return BadRequest("Query is required.");
            }

            // Callback URL is required and must be valid
            if (string.IsNullOrWhiteSpace(request.CallbackUrl))
            {
                return BadRequest("Callback URL is required.");
            }
            if (!Uri.TryCreate(request.CallbackUrl, UriKind.Absolute, out _))
            {
                return BadRequest("Callback URL must be a valid absolute URL.");
            }

            // Source URL is optional but must be valid if provided
            if (!string.IsNullOrEmpty(request.SourceUrl) && 
                !Uri.TryCreate(request.SourceUrl, UriKind.Absolute, out _))
            {
                return BadRequest("Source URL must be a valid absolute URL if provided.");
            }

            try
            {
                var researchId = _legislativeReportingService.StartReportGeneration(request);

                var response = new ResearchStartResponse
                {
                    ResearchId = researchId,
                    Message = "Research started, callbacks will be sent to " + request.CallbackUrl,
                    Status = "started"
                };

                return Ok(response);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to start research for request {RequestId}", request.Id);
                return BadRequest($"Failed to start research: {ex.Message}");
            }
        }
    }
}
