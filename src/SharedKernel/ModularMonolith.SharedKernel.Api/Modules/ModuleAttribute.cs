namespace ModularMonolith.SharedKernel.Api.Modules;

/// <summary>Declares a module's name. <see cref="ModuleBase"/> reads it from the concrete module type.</summary>
/// <param name="name">The module's name.</param>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
public sealed class ModuleAttribute(string name) : Attribute
{
    /// <summary>The module's name.</summary>
    public string Name { get; } = name;

    /// <summary>A short description of what the module owns.</summary>
    public string? Description { get; set; }
}
