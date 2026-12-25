using StoryCADLib.Models;

namespace StoryCollaborator.Models;

/// <summary>
/// Result of a workflow execution.
/// </summary>
public class WorkflowResult
{
    /// <summary>
    /// Whether the workflow executed successfully.
    /// </summary>
    public bool Success { get; set; }

    /// <summary>
    /// Error message if execution failed.
    /// </summary>
    public string? ErrorMessage { get; set; }

    /// <summary>
    /// Status messages collected during execution.
    /// </summary>
    public List<string> StatusMessages { get; } = new();

    /// <summary>
    /// Properties that were updated during execution.
    /// Key format: "ElementLabel.PropertyName"
    /// </summary>
    public Dictionary<string, object> UpdatedProperties { get; } = new();

    /// <summary>
    /// Typed pending updates extracted from AI response; consumed by ApplyUpdates.
    /// </summary>
    public List<PendingUpdate> PendingUpdates { get; } = new();

    /// <summary>
    /// Collaborator #272: names of the properties the model kept (field state Unchanged, or a
    /// proposal equal to the filled current value). Classify drops them as NoOp; the summary
    /// message names them so the writer can see they were examined.
    /// </summary>
    public List<string> KeptProperties { get; } = new();

    /// <summary>
    /// Collaborator #267: what the model reported as not both true (<c>faults</c> in its answer).
    /// </summary>
    public List<Contradiction> Contradictions { get; } = new();

    /// <summary>
    /// Collaborator #216: per-key intent from root JSON <c>field_states</c>.
    /// Key is the output JSON key (<c>JsonKey ?? Property</c>). Absent key means compare live vs proposed.
    /// </summary>
    public Dictionary<string, OutputFieldState> FieldStates { get; } =
        new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// The raw AI response text (for debugging).
    /// </summary>
    public string? RawResponse { get; set; }

    /// <summary>
    /// The assembled prompt sent to the LLM (template with values substituted). On the proxy
    /// path this is set only when the Worker echoed the prompt (a dev Worker, on request).
    /// </summary>
    public string? AssembledPrompt { get; set; }

    /// <summary>
    /// The coach system message the Worker sent with the prompt, when echoed. Null otherwise.
    /// </summary>
    public string? SystemPrompt { get; set; }

    /// <summary>
    /// SHA-256 hex of the proxy template before argument substitution, from the X-Template-Hash response header.
    /// Null when the direct fallback path was used instead of the proxy.
    /// </summary>
    public string? RemoteTemplateHash { get; set; }

    /// <summary>
    /// Cost reported by the proxy's <c>collab_cost</c> SSE event.
    /// Null when the proxy sent no cost event (old Worker, unpriced model, direct-OpenAI fallback path).
    /// </summary>
    public ProxyCostInfo? Cost { get; set; }

    /// <summary>
    /// Collaborator #208: analysis-only orphan bind GUID from SceneBuilder JSON.
    /// Not a SceneModel property. Accept uses this when the Scene is an orphan.
    /// </summary>
    public Guid? ProposedOwnerGuid { get; set; }

    /// <summary>
    /// Collaborator #208: display name for the proposed orphan owner (Notes fallback).
    /// </summary>
    public string? ProposedOwnerName { get; set; }

    /// <summary>
    /// Creates a successful result.
    /// </summary>
    public static WorkflowResult Succeeded()
    {
        return new WorkflowResult { Success = true };
    }

    /// <summary>
    /// Creates a failed result with error message.
    /// </summary>
    public static WorkflowResult Failed(string errorMessage)
    {
        return new WorkflowResult
        {
            Success = false,
            ErrorMessage = errorMessage
        };
    }
}
