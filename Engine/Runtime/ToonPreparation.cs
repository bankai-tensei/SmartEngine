using System.Text.Json;
using Godot;

namespace SmartEngine.Runtime.Internal;

/// <summary>What models/&lt;name&gt;.toon.json says about a model. It may be empty: {}.</summary>
/// <param name="Nose">See <see cref="ToonCharacterOptions.Nose"/>.</param>
/// <param name="Hands">Shapes of the hands (<see cref="HandShape"/>) for fingers that are longer or shorter than usual: 17 angles each.</param>
internal sealed record ToonRecipe(System.Numerics.Vector3? Nose = null, System.Numerics.Vector3? Chin = null, float? RoundHair = null, Dictionary<string, float[]>? Hands = null);

/// <summary>Runs instead of the game (<c>--characters</c>), started by the smart tool: finds the parts of models and writes them to
/// files (<see cref="ToonFile"/>), so that the game itself does not have to. Also puts the pictures of a face together, and writes the
/// front view of each face, to draw such pictures on.</summary>
/// <param name="faces">Folder with a folder of pictures for each model.</param>
/// <param name="pictures">Folder for the front views.</param>
internal sealed class ToonPreparation(Node root, string[] models, string faces, string pictures, JsonSerializerOptions json) : IGameRunner
{
    private int _next;

    public void Process(double delta)
    {
        if (_next > models.Length) return;
        if (_next == models.Length)
        {
            _next++;
            root.GetTree().Quit();
            return;
        }
        var model = models[_next++];
        try
        {
            var recipe = JsonSerializer.Deserialize<ToonRecipe>(Godot.FileAccess.GetFileAsString(model.GetBaseName() + ".toon.json"), json) ?? new ToonRecipe();
            var plain = new ToonCharacterOptions();
            foreach (var (shape, angles) in recipe.Hands ?? [])
                if (!Enum.TryParse<HandShape>(shape, ignoreCase: true, out _) || angles.Length != HandBones.Angles)
                    throw new InvalidDataException($"hands: '{shape}' must be one of {string.Join(", ", Enum.GetNames<HandShape>())} with {HandBones.Angles} angles.");
            var name = model.GetFile().GetBaseName();
            var front = Image.CreateEmpty(FaceSheet.Front.X, FaceSheet.Front.Y, false, Image.Format.Rgba8);
            var parts = ToonCharacter.FindParts(root, model, plain with
            {
                Nose = recipe.Nose?.ToGodot(), Chin = recipe.Chin?.ToGodot(), RoundHair = recipe.RoundHair ?? plain.RoundHair,
            }, front);
            Directory.CreateDirectory(pictures);
            front.FlipX();
            front.SavePng(Path.Combine(pictures, name + "_face.png"));
            ToonFile.Save(model, new ToonReady(parts, recipe.Hands, FaceSheet.Read(Path.Combine(faces, name))));
            GD.Print($"[characters] {model}");
        }
        catch (Exception ex)
        {
            GD.PushError($"{model}: {ex.Message}");
        }
    }

    public void Input(InputEvent e) { }
}
