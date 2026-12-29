using System.Numerics;

namespace SmartEngine.Runtime;

/// <summary>One camera of data/views.json: { "name": "platform", "at": [0, 1.6, 4], "to": [0, 1, 0], "fov": 60 }.</summary>
public sealed record ViewPoint(string Name, Vector3 At, Vector3 To, float Fov = 60);
