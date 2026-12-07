<div align="center">

<!-- Replace with your banner path (e.g. ./docs/banner.svg) -->
![C7N Banner](./docs/banner.svg)

# C7N

**A workflow execution engine and REST API built with C# and .NET 10.**

[![.NET 10](https://img.shields.io/badge/.NET-10.0-512BD4?style=flat-square&logo=dotnet)](https://dotnet.microsoft.com/)
[![C#](https://img.shields.io/badge/C%23-14-239120?style=flat-square&logo=csharp)](https://learn.microsoft.com/dotnet/csharp/)
[![ASP.NET Core](https://img.shields.io/badge/ASP.NET%20Core-Minimal%20APIs-512BD4?style=flat-square)](https://learn.microsoft.com/aspnet/core/)
[![OpenAPI](https://img.shields.io/badge/OpenAPI-3.1-6BA539?style=flat-square&logo=openapiinitiative)](https://spec.openapis.org/oas/v3.1.0)
[![xUnit](https://img.shields.io/badge/Tests-xUnit-512BD4?style=flat-square)](https://xunit.net/)

</div>

---

## About

**C7N** is a node-based workflow engine written in **C# / .NET 10**. Workflows are defined as JSON graphs of nodes and connections, executed concurrently on the server, and monitored live via SSE.

The visual editor lives in a separate repository to keep this repo focused purely on the engine and API:

* **Backend & Engine (this repo):** `C7N.Engine`, `C7N.Api`, and `C7N.Tests`
* **Frontend:** [`C7N.Web`](https://github.com/FranciscoOssian/C7N.Web) — visual workflow editor consuming the OpenAPI contract and SSE stream

---

## Overview

* **Built-in nodes:** `ManualTriggerNode`, `HttpRequestNode`, `SetNode`, and `IfNode` (`true` / `false` branching)
* **Node execution policies:** `OnDemand` (default), `WaitAll`, and `EveryToken`
* **Template expressions:** `<< path.to.field >>` placeholders resolved against merged upstream node outputs
* **Real-time updates:** asynchronous execution (`202 Accepted`) with live `text/event-stream` (SSE) events and execution snapshots
* **Project layout:**
  * `C7N.Engine` — core execution engine, nodes, connections, template resolver, and node registry
  * `C7N.Api` — ASP.NET Core Minimal APIs, OpenAPI 3.1 spec, SSE endpoints, and in-memory repositories
  * `C7N.Tests` — xUnit test project

---

## How to Run Locally

### Prerequisites

* [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)

### Build, test, and start the API

```bash
git clone https://github.com/YOUR-USERNAME/C7N.git
cd C7N

dotnet build
dotnet test
dotnet run --project C7N.Api
```

By default (`http` profile in `launchSettings.json`), the API starts at:

* **Base URL:** `http://localhost:5195`
* **OpenAPI Spec (Development):** `http://localhost:5195/openapi/v1.json`

### Quick Start Example

**1. Create a workflow (`POST /workflows`):**

```bash
curl -X POST http://localhost:5195/workflows \
  -H "Content-Type: application/json" \
  -d '{
    "id": "workflow-posts-user",
    "name": "Fetch Post then User",
    "nodes": [
      {
        "id": "trigger-001",
        "name": "Manual Start",
        "type": "ManualTriggerNode",
        "parameters": {}
      },
      {
        "id": "http-001",
        "name": "Get Post 1",
        "type": "HttpRequestNode",
        "parameters": {
          "url": "https://jsonplaceholder.typicode.com/posts/1",
          "method": "GET"
        }
      },
      {
        "id": "http-002",
        "name": "Get Post Author",
        "type": "HttpRequestNode",
        "parameters": {
          "url": "https://jsonplaceholder.typicode.com/users/<< body.userId >>",
          "method": "GET"
        }
      }
    ],
    "connections": [
      {
        "sourceNodeId": "trigger-001",
        "sourceOutputId": "main",
        "targetNodeId": "http-001",
        "targetInputId": "main"
      },
      {
        "sourceNodeId": "http-001",
        "sourceOutputId": "main",
        "targetNodeId": "http-002",
        "targetInputId": "main"
      }
    ]
  }'
```

**2. Execute the workflow (`POST /workflows/{id}/execute`):**

```bash
curl -X POST http://localhost:5195/workflows/workflow-posts-user/execute
# Returns 202 Accepted: { "executionId": "<execution-id>" }
```

**3. Stream live events or fetch the execution snapshot:**

```bash
# Live SSE stream
curl -N http://localhost:5195/executions/<execution-id>/events

# Execution snapshot
curl http://localhost:5195/executions/<execution-id>
```

---

## API Endpoints

| Method | Route | Description |
| :--- | :--- | :--- |
| `GET` | `/nodes` | List available node types, parameters, and output handles |
| `GET` | `/workflows` | List workflow summaries |
| `POST` | `/workflows` | Create a workflow |
| `GET` | `/workflows/{id}` | Get a workflow by ID |
| `PUT` | `/workflows/{id}` | Update an existing workflow |
| `DELETE` | `/workflows/{id}` | Delete a workflow |
| `POST` | `/workflows/{id}/execute` | Start workflow execution in background (`202 Accepted`) |
| `GET` | `/executions` | List execution snapshot IDs |
| `GET` | `/executions/{id}` | Get execution snapshot |
| `GET` | `/executions/{id}/events` | Subscribe to live execution events (SSE) |
| `DELETE` | `/executions/{id}` | Delete an execution snapshot |

---

## To-Do

* [ ] Expand unit and API integration tests in `C7N.Tests` (xUnit + `WebApplicationFactory`)
* [ ] Add PostgreSQL persistence with Entity Framework Core
* [ ] Engine hardening (cooperative cancellation with `CancellationToken`, loop/step limits, bounded SSE channels, parameter resolution optimization)
* [ ] Write full documentation in the repository **Wiki**
* [ ] Decouple `HttpClient` in `HttpRequestNode` (`internal` constructor + `FakeHttpMessageHandler`) for network-free unit tests