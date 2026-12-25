using System;
using System.Collections.Generic;

namespace StoryCollaborator.Models;

/// <summary>
/// Collaborator #267: one side of a contradiction, in the model's words. <paramref name="Name"/> is
/// what the model called it, which may be the name of a property. <paramref name="Texts"/> has more
/// than one text when the side is a list, such as a character's traits.
/// </summary>
public sealed record ContradictionSide(string? Name, IReadOnlyList<string> Texts);

/// <summary>
/// Collaborator #267: two things that the model reported as not both true. <paramref name="About"/>
/// is the element that the run was about.
/// </summary>
public sealed record Contradiction(ContradictionSide First, ContradictionSide Second, Guid About);
