# CallbackService Implementation Specification

## Overview
Simple callback service for notifying initial callers of research status and completion via HTTP webhooks.

## Architecture
- **Service-based approach**: Centralized callback logic in dedicated service
- **Fire-and-forget**: Asynchronous callbacks without blocking research workflow
- **Silent failure handling**: Callback failures don't break research processing
- **Simple POCOs**: Minimal payload structures for status and completion

## Implementation Plan

### Phase 1: Core Infrastructure (30 min)
**Objective**: Create callback models and service interface

**Files to Create/Modify**:
1. `LegislativeReporter.Common/Models/CallbackPayloads.cs`
2. `LegislativeReporter.Common/Interfaces/ICallbackService.cs`

**Checkpoint 1**: Models and interface defined, builds successfully

### Phase 2: Service Implementation (45 min)
**Objective**: Implement callback service with HTTP client

**Files to Create**:
1. `LegislativeReporter.Infrastructure/Services/CallbackService.cs`

**Key Features**:
- Constructor injection of `IHttpClientFactory`
- Status update method: `SendStatusAsync(string status, string message)`
- Completion method: `SendCompletionAsync(string status, object result)`
- Automatic retry with exponential backoff (max 3 attempts)
- Silent exception handling

**Checkpoint 2**: Service implemented and unit testable

### Phase 3: Integration Points (30 min)
**Objective**: Wire callback service into existing workflow

**Files to Modify**:
1. `LegislativeReporter.ContentAggregator/Services/ContentAggregationService.cs`
2. `LegislativeReporter.WebAPI/Controllers/ResearchController.cs`

**Integration Points**:
- Research started callback
- Progress updates during aggregation
- Completion notification with results
- Error notifications

**Checkpoint 3**: Callbacks firing at key workflow points

### Phase 4: Configuration & Testing (30 min)
**Objective**: Add configuration and basic testing

**Files to Create/Modify**:
1. `appsettings.json` - Callback timeout settings
2. Basic integration test

**Checkpoint 4**: Configuration working, basic test passing

## Technical Specifications

### Callback Payloads
```csharp
public class StatusCallbackPayload
{
    public string ResearchId { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;
}

public class CompletionCallbackPayload
{
    public string ResearchId { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public object Result { get; set; } = new();
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;
}
```

### Service Interface
```csharp
public interface ICallbackService
{
    Task SendStatusAsync(string status, string message);
    Task SendCompletionAsync(string status, object result);
    Task SendErrorAsync(string errorMessage);
}
```

### Status Flow
1. **ResearchStarted** - When research begins
2. **ContentAggregating** - When content aggregation starts
3. **Analyzing** - When analysis begins
4. **Completed** - When research finishes successfully
5. **Failed** - When research fails

## Configuration
```json
{
  "CallbackService": {
    "TimeoutSeconds": 30,
    "MaxRetries": 3,
    "RetryDelayMilliseconds": 1000
  }
}
```

## Testing Strategy
- Unit tests for CallbackService
- Integration test with mock HTTP server
- End-to-end test with actual callback endpoint

## Success Criteria
- [ ] Callbacks sent at all specified workflow points
- [ ] Callback failures don't break research processing
- [ ] Service handles network timeouts gracefully
- [ ] Configuration values respected
- [ ] No performance impact on research workflow

## Rollback Plan
If issues arise:
1. Disable callback feature via configuration flag
2. Remove callback service registration in Program.cs
3. Revert to synchronous response model

## Timeline
- **Total Estimated Time**: 2.5 hours
- **Phase 1**: 30 minutes
- **Phase 2**: 45 minutes  
- **Phase 3**: 30 minutes
- **Phase 4**: 30 minutes
- **Buffer**: 15 minutes

## Next Steps
1. Review and approve specification
2. Begin Phase 1 implementation
3. Test each checkpoint before proceeding
4. Deploy incrementally with feature flag