namespace ModularMonolith.Modules.Catalog.Application.Persistence;

/// <summary>
/// Commits this module's changes. Each module has its own interface, because the container keeps
/// one registration per service: with the shared interface alone, one module would save another
/// module's context and store nothing.
/// </summary>
public interface ICatalogUnitOfWork : IUnitOfWork;
