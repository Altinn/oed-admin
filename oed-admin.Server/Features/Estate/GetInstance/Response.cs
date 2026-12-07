using Altinn.Platform.Storage.Interface.Models;

namespace oed_admin.Server.Features.Estate.GetInstance;

/// <param name="Model">
/// The estate's oed.estate_model row as JSON; null when it has none, or a row of another party (Altinn/oed#1907).
/// </param>
public record Response(Instance? Instance, string? Model);