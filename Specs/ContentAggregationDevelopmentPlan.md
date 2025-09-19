# Content Aggregation Development Plan

This document outlines a phased approach to building the `ContentAggregationService`. The plan is designed to deliver a robust, testable, and adaptable solution capable of handling diverse and changing legislative data sources.

---

## Current Status & Next Steps

**Date:** 2025-09-08

### Progress Update
- **Phases 0, 1, and 2 are complete.** The foundational logic for the search-and-verify workflow is in place.
- A new strategic refinement, **Phase 2.5**, has been added to the plan to implement a more efficient "Direct Hit" retrieval method before falling back on the web search.

### Next Steps
We will now begin **Phase 2.5: Smart Retrieval (Direct Hit)**. After this is complete, we will proceed with the original Phase 3 and 4.

---

## Guiding Principles

1.  **Orchestrator Pattern**: The core logic will reside in a C# "Orchestrator" (`ContentAggregationService`). This class directs the workflow using standard C# code (`if/else`, loops). It provides simplicity, predictability, and easy debugging.
2.  **Agentic by Design (Solving the "Snowflake" Problem)**: All complex analysis and reasoning tasks (like understanding a query or verifying a document) will be delegated to AI "agents" (Semantic Kernel plugins). We will **not** write custom parsers for each state's website. Instead, we will build a single, intelligent verification agent that can understand legislative text from any source, making the system resilient to changes in source formatting.
3.  **Test-Driven Development**: The architecture will be built on dependency injection (`Kernel`, `HttpClient`) to ensure all components are independently testable.
4.  **Code Quality**: Always favor simplicity over bloat.  Don't over-engineer.  Genius is defined as making the complicated easy to understand and follow.  This code should be predictable, clean, simple, and well documented. Don't add something if it isn't essential.  Your goal is to do the most work with as little code as possible.  Keep it simple.  Keep it clean.  Keep these principles top of mind throughout the process.

---

## Phase 0: Foundation & Bedrock Integration

This phase focuses on setting up the core dependencies and project structure.

- [x] **Integrate AWS Bedrock Connector**
- [x] **Refactor for Dependency Injection**
- [x] **Establish Plugin Structure**

---

## Phase 1: The Analysis Core

This phase implements the first agentic step: understanding the user's initial request.

- [x] **Implement the Analysis Plugin**
- [x] **Build the Initial Orchestrator Logic**

---

## Phase 2: The Search & Verification Workflow

This is the most critical phase, where we build the agent that handles the "unique snowflakes."

- [x] **Implement the Search Logic**
- [x] **Build the Verification Agent**
- [x] **Integrate the Verification Agent (Optimized)**
- [x] **Implement Multi-Result Synthesis & Retry Logic**

---

## Phase 2.5: Smart Retrieval (Direct Hit)

This new phase implements a more intelligent retrieval strategy to attempt a direct URL construction before falling back to a web search.

- [ ] **Build a New `FindLatestVersionLink` Agent**:
    - [ ] Create a new plugin folder `Plugins/LinkFinderPlugin/FindLatestVersionLink`.
    - [ ] Design a prompt that analyzes the HTML of a legislative overview page and extracts the specific URL that points to the latest version of the bill text.
    - [ ] Create the `config.json` for this new plugin.

- [ ] **Implement the "Direct Hit" Workflow**:
    - [ ] Create a new `private async Task<ContentAggregationResult?> AttemptDirectHitAsync(QueryAnalysis analysis)` helper method in `ContentAggregationService`.
    - [ ] This method will use the `LegislativeDataSourcePlugin` to get the `overview` URL pattern for the given jurisdiction.
    - [ ] It will construct the URL, download the page content, and then invoke the new `FindLatestVersionLink` agent.
    - [ ] If a definitive link is found, it will download that final document and return it.
    - [ ] If it fails at any step, it will return `null`.

- [ ] **Update the Main Orchestrator**:
    - [ ] In `ContentAggregationService.SearchAsync`, call the new `AttemptDirectHitAsync` method after the initial analysis.
    - [ ] If the result is not `null`, return it immediately.
    - [ ] If the result is `null`, proceed to the existing `PerformSearchWorkflow` as a fallback.

---

## Phase 3: Direct Retrieval & Content Parsing

This phase handles the simpler "visit" workflow and standardizes content extraction.

- [ ] **Implement the Direct Retrieval Workflow**
- [ ] **Build a Content Parsing Utility**

---

## Phase 4: Testing & Refinement

This phase ensures the solution is robust and reliable.

- [ ] **Write Unit Tests**
- [ ] **Write Plugin Tests**
- [ ] **Implement End-to-End Logging**
