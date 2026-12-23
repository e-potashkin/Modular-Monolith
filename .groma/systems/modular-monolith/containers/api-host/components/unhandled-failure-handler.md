---
type: C4 Component
title: Unhandled failure handler
status: stable
groma:
  id: unhandled-failure-handler
  parent: api-host
  code:
    - scanner: csharp
      file: src/SharedKernel/ModularMonolith.SharedKernel.Api/ErrorHandling/UnhandledExceptionHandler.LogMessages.cs
      symbol: UnhandledExceptionHandlerLogMessages
    - scanner: csharp
      file: src/SharedKernel/ModularMonolith.SharedKernel.Api/ErrorHandling/UnhandledExceptionHandler.cs
      symbol: UnhandledExceptionHandler
    - scanner: csharp
      file: src/SharedKernel/ModularMonolith.SharedKernel.Api/ErrorHandling/UnhandledExceptionHandlerExtensions.cs
      symbol: UnhandledExceptionHandlerExtensions
  technology: ASP.NET Core exception handler
  color: blue
  icon: bug
description: Answers an unexpected exception with one fixed error body.
---

The last resort for exceptions that no handler expected, including a failed domain-event handler. It logs the exception and answers with a fixed problem body that reveals no detail. A request the server refuses to read keeps its own status code; everything else is a 500.
