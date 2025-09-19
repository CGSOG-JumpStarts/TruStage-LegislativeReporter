# Specification: Agentic URL Builder

**Version:** 1.0
**Status:** Inception

This document outlines the specification for a new "Agentic URL Builder" feature. This feature will replace the current static URL construction mechanism with a flexible, AI-driven process for the "Smart Retrieval" (Direct Hit) workflow.

---

## 1. Overview

The current "Direct Hit" feature relies on simple, brittle string replacement to construct URLs for legislative overview pages. This approach does not scale across the diverse and inconsistent URL structures of various legislative websites.

This specification details a new approach that uses a "spoken word" or natural language prompt-driven agent to construct these URLs. This will make the system more robust, flexible, and easier to maintain, as the logic for URL construction will be defined in plain English within the `legislative-sources.json` configuration file.

The goal of this enhancement is to guide the system directly to the bills overview page which would include metadata about the state of the bill, and direct links to the published versions of the bill.


## 2. Guiding Principles

- **Agent-First:** The default approach for complex string manipulation, like URL construction, should be to leverage a Large Language Model (LLM).
- **Configuration-Driven:** The behavior of the agent should be defined entirely within the `legislative-sources.json` file, allowing for easy updates without code changes.
- **Fail Gracefully:** The system must be resilient. If the new agentic process fails, it should fall back to the existing, simpler mechanism to ensure maximum availability.
- **Traceability:** All work should be traceable back to this document. The implementation will be done in phases, and the status of each phase will be tracked here.

## 3. Requirements & Scope

### 3.1. Functional Requirements

- **REQ-01:** The system **must** be able to construct a URL for a bill's **overview page** using a natural language prompt provided in a configuration file.
- **REQ-02:** The URL-building agent **must** have access to data from the `QueryAnalysis` result (e.g., `jurisdiction`, `billType`, `billNumber`) and the source's `metadata` (e.g., `session`, `sessionYear`).
- **REQ-03:** The system **must** allow for specifying a specific, potentially smaller/faster, AI model for the URL construction task on a per-source basis.
- **REQ-04:** If the agentic URL construction fails or is not configured for a given source, the system **must** fall back to the legacy string-replacement method.
- **REQ-05:** The system **must** validate that the output from the agent is a well-formed URL.

### 3.2. Out of Scope

- **OOS-01:** This enhancement only applies to the "Direct Hit" (`AttemptDirectHitAsync`) workflow. It does not affect the main search workflow.
- **OOS-02:** The UI for managing the `legislative-sources.json` file is not part of this effort. Configuration changes will be made by editing the JSON file directly.

### 3.1. Technical Requirements

- **TECH-01:** The solution **must** be implemented using the existing Semantic Kernel framework.
- **TECH-02:** The solution **must** be compatible with the existing logging and error-handling mechanisms in the `ContentAggregationService`.
- **TECH-03:** The solution **must** be implemented in C# and integrate seamlessly with the existing codebase.
- **TECH-04:** The solution **must** be the simplest possible implementation that meets the requirements, avoiding unnecessary complexity.


## 4. Detailed Design

### 4.1. `legislative-sources.json` Schema Changes

The `urlPatterns` object for a given source will be augmented with an optional `urlBuilder` object.

```json
"urlPatterns": {
  "overview": "https://some.site.gov/bills/{billType}/{billNumber}",
  "urlBuilder": {
    "prompt": "Create the URL for the bill's main page. The path should be '/bills/{session_year}/{bill_type_lower}/{bill_number_padded}'. The session_year is the four-digit year from the metadata. The bill_type_lower is the bill type, converted to lowercase. The bill_number_padded is the bill number, padded with leading zeros to a total of 4 digits.",
    "model": "claude-3-haiku"
  }
}
```

- **`urlBuilder` (object, optional):** If present, enables the agentic workflow.
  - **`prompt` (string, required):** The natural language instructions for the agent.
  - **`model` (string, optional):** The ID of the AI model to use. If omitted, the system's default chat completion model will be used.

### 4.2. `UrlBuilderPlugin` Design

A new Semantic Kernel plugin will be created to handle the URL construction. Its goal is to return a JSON array of likely URL candidates.

- **Location:** `LegislativeReporter.ContentAggregator/Plugins/UrlBuilderPlugin/BuildUrl/`
- **`config.json`:**
  ```json
  {
    "schema": 1,
    "type": "prompt",
    "description": "Constructs a JSON array of likely URL candidates based on natural language instructions.",
    "execution_settings": {
      "default": {
        "max_tokens": 300,
        "temperature": 0.0
      }
    },
    "input_variables": [
      { "name": "instructions", "description": "The natural language prompt describing how to build the URL.", "required": true },
      { "name": "jurisdiction", "description": "The bill's jurisdiction (e.g., 'California').", "required": true },
      { "name": "billType", "description": "The type of the bill (e.g., 'AB', 'SB').", "required": true },
      { "name": "billNumber", "description": "The number of the bill (e.g., '123').", "required": true },
      { "name": "fullBill", "description": "The full bill identifier (e.g., 'AB123').", "required": true },
      { "name": "metadata", "description": "The JSON string of the source's metadata object.", "required": false }
    ]
  }
  ```
- **`skprompt.txt`:**
  ```prompt
  Your task is to construct a JSON array of likely URL candidates for a bill, based on a set of instructions. Order the URLs from most likely to least likely.

  Instructions:
  {{$instructions}}

  ---
  Use the following data to construct the URLs:
  - Jurisdiction: {{$jurisdiction}}
  - Bill Type: {{$billType}}
  - Bill Number: {{$billNumber}}
  - Full Bill ID: {{$fullBill}}
  - Metadata: {{$metadata}}
  ---

  Return only a single, well-formed JSON array of strings, where each string is a complete URL. For example:
  ["https://example.com/bill/path1", "https://example.com/bill/path2"]
  ```

### 4.3. Orchestration Logic (`ContentAggregationService`)

The `AttemptDirectHitAsync` method will be modified to incorporate the new workflow.

1.  Check if the selected `source` contains a `urlBuilder` object.
2.  **If YES:**
    a. Prepare `KernelArguments` using data from `QueryAnalysis` and the source's `metadata`.
    b. Invoke the `UrlBuilderPlugin`.
    c. Validate the agent's response. It must be a parsable JSON array of URL strings.
    d. If validation fails, log a warning and trigger the fallback mechanism.
    e. **If validation succeeds, iterate through the URL candidates:**
       i. For each `url` in the array:
          - Attempt to download the content from the `url`.
          - If successful, run `VerifyContentAsync` on the content.
          - If verification is successful, **stop and return this result immediately.**
          - If download or verification fails, log it and continue to the next URL.
    f. If the loop completes with no successful hit, trigger the fallback mechanism.
3.  **If NO (or if fallback is triggered):**
    a. Use the existing simple string replacement on the `overview` pattern.
4.  Continue the rest of the Direct Hit process.

## 5. Implementation Phases

This project will be implemented in the following phases.

### Phase 1: Scaffolding & Configuration

- [ ] **Task 1.1:** Create the directory structure for the `UrlBuilderPlugin`.
- [ ] **Task 1.2:** Create the `config.json` file for the plugin.
- [ ] **Task 1.3:** Create the `skprompt.txt` file for the plugin.
- [ ] **Task 1.4:** Update `legislative-sources.json` for one jurisdiction (e.g., California) with a `urlBuilder` object for testing.

**Status:** Not Started

### Phase 2: Agentic Implementation

- [ ] **Task 2.1:** Modify `ContentAggregationService` to import the new `UrlBuilderPlugin`.
- [ ] **Task 2.2:** Implement the logic in `AttemptDirectHitAsync` to invoke the `UrlBuilderPlugin` when a `urlBuilder` is present.
- [ ] **Task 2.3:** Implement the iteration logic to handle the JSON array of URL candidates.
- [ ] **Task 2.4:** Pass the required data (`QueryAnalysis`, `metadata`) to the plugin.

**Status:** Not Started

### Phase 3: Integration & Fallback

- [ ] **Task 3.1:** Implement the fallback logic to use the legacy method if the agent fails or the URL candidate loop completes without a hit.
- [ ] **Task 3.2:** Add JSON and URL validation for the agent's output.
- [ ] **Task 3.3:** Add logging to provide visibility into which path (agent or legacy) was taken and which candidate URL is being attempted.

**Status:** Not Started

### Phase 4: Testing & Documentation

- [ ] **Task 4.1:** Write unit tests to verify the new logic, including the iteration and fallback mechanisms.
- [ ] **Task 4.2:** Perform end-to-end testing for the configured jurisdiction to ensure the correct URL is generated and used.
- [ ] **Task 4.3:** Update this specification document to reflect the final implementation and mark all phases as complete.

**Status:** Not Started

## 6. Acceptance Criteria

- [ ] All tasks in all implementation phases are complete.
- [ ] A "Direct Hit" request for a jurisdiction with a valid `urlBuilder` configuration successfully generates and iterates through the URLs from the agent, finding the correct document.
- [ ] A "Direct Hit" request for a jurisdiction where the agent is configured but fails (or returns an invalid JSON) successfully falls back to the legacy method.
- [ ] A "Direct Hit" request where the agent provides a list of URLs, but none of them result in a verified document, successfully falls back to the legacy method.
- [ ] A "Direct Hit" request for a jurisdiction *without* a `urlBuilder` configuration continues to work as before.
- [ ] The project's existing tests (if any) still pass.
- [ ] This document is updated to a "Completed" status.

---

## Future Enhancement: Content Resolution Strategy

**Date Added:** 2025-09-10  
**Priority:** Medium (post-happy path validation)

### Problem Identified
During California testing, discovered that some jurisdictions use JavaScript redirect pages for PDF downloads rather than direct PDF URLs. Example:
- UrlBuilder + LinkFinder successfully extract: `https://leginfo.legislature.ca.gov/faces/billPdf.xhtml?bill_id=202520260AB1393&version=20250AB139399INT`
- ContentParser receives HTML with auto-executing JavaScript instead of PDF content
- JavaScript triggers POST request to actually download PDF

### Architectural Concern
Jurisdiction-specific workarounds would create maintenance fragility. Need generic, scalable solution.

### Proposed Solution: HTTP HEAD Request Routing

**Concept**: Use HTTP HEAD requests to detect content type before full download, enabling smart routing without jurisdiction-specific logic.

```csharp
// Lightweight content type detection
public static async Task<string?> GetContentTypeAsync(string url, HttpClient httpClient)
{
    using var response = await httpClient.SendAsync(
        new HttpRequestMessage(HttpMethod.Head, url), 
        HttpCompletionOption.ResponseHeadersRead
    );
    return response.Content.Headers.ContentType?.MediaType;
}

// Smart routing based on content type
return contentType switch
{
    "application/pdf" => await HandleDirectPdf(url, httpClient),
    "text/html" => await HandleHtmlContent(url, httpClient, returnRawHtml),
    "text/plain" => await httpClient.GetStringAsync(url),
    _ => await HandleFallback(url, httpClient)
};
```

### Benefits
- **Generic**: Works across all jurisdictions without custom logic
- **Lightweight**: HEAD requests only fetch headers
- **Resilient**: Easy to skip problematic URLs and try next candidate
- **Architectural Consistency**: Maintains agent-first, configuration-driven approach

### Implementation Tasks (Future)
- [ ] Add HTTP HEAD request utility to ContentParser
- [ ] Implement JavaScript redirect page detection
- [ ] Add content-type-based routing logic
- [ ] Enhance URL candidate iteration to skip problematic patterns
- [ ] Add logging for content resolution path decisions

### Notes
This enhancement should be implemented after happy path validation with solid jurisdictions like Oregon.
