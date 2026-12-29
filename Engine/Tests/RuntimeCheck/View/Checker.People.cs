using System.Collections;
using Godot;
using SmartEngine.Runtime;
using SmartEngine.Runtime.Internal;

namespace RuntimeCheck.View;

/// <summary>Gestures, fingers, swinging hair and cloth, and pictures of a face, on a person made of bones only.</summary>
public partial class Checker
{
    /// <summary>Arms to the sides (T-pose), looks towards -Z, with fingers, a ponytail and the back of a coat.</summary>
    private static Skeleton3D Person(Node3D model)
    {
        var skeleton = model.Add(new Skeleton3D());
        void Bone(string name, string? parent, Vector3 at)
        {
            int bone = skeleton.AddBone(name);
            if (parent != null) skeleton.SetBoneParent(bone, skeleton.FindBone(parent));
            skeleton.SetBoneRest(bone, new Transform3D(Basis.Identity, at));
        }
        Bone("Hips", null, new(0, 1, 0));
        Bone("Spine", "Hips", new(0, 0.2f, 0));
        Bone("Neck", "Spine", new(0, 0.3f, 0));
        Bone("Head", "Neck", new(0, 0.1f, 0));
        foreach (var (side, x) in new[] { ("Left", -1f), ("Right", 1f) })
        {
            Bone(side + "Arm", "Spine", new(0.15f * x, 0.25f, 0));
            Bone(side + "ForeArm", side + "Arm", new(0.25f * x, 0, 0));
            Bone(side + "Hand", side + "ForeArm", new(0.25f * x, 0, 0));
            foreach (var (finger, z) in new[] { ("Thumb", -0.03f), ("Index", -0.025f), ("Middle", -0.005f), ("Ring", 0.012f), ("Pinky", 0.028f) })
            {
                Bone($"{side}Hand{finger}1", side + "Hand", new((finger == "Thumb" ? 0.03f : 0.09f) * x, finger == "Thumb" ? -0.01f : 0, z));
                for (int i = 2; i <= 4; i++) Bone($"{side}Hand{finger}{i}", $"{side}Hand{finger}{i - 1}", new(0.025f * x, 0, finger == "Thumb" ? -0.01f : 0));
            }
            Bone(side + "UpLeg", "Hips", new(0.1f * x, 0, 0));
            Bone(side + "Leg", side + "UpLeg", new(0, -0.45f, 0));
            Bone(side + "Foot", side + "Leg", new(0, -0.45f, 0));
        }
        Bone("Tail1", "Head", new(0, 0.1f, 0.12f));
        for (int i = 2; i <= 4; i++) Bone("Tail" + i, "Tail" + (i - 1), new(0, -0.15f, 0));
        Bone("CoatBack1", "Hips", new(0, 0, 0.12f));
        Bone("CoatBack2", "CoatBack1", new(0, -0.3f, 0.02f));
        skeleton.ResetBonePoses();
        return skeleton;
    }

    private IEnumerator People()
    {
        var world = GetTree().Root.Add(new Node3D());
        var model = world.Add(new Node3D());
        var skeleton = Person(model);
        var rig = new HumanRig(model, skeleton);
        Vector3 At(string bone) => model.GlobalTransform * skeleton.GetBoneGlobalPose(skeleton.FindBone(bone)).Origin;
        Check(rig.HasFingers, "Finds the fingers.");

        // Fingers close towards the palm, also from a T-pose with the palms down.
        float Open() => At("RightHandMiddle4").DistanceTo(At("RightHand"));
        rig.Hands(HandShape.Flat, HandShape.Flat);
        rig.Pose(new Dictionary<Joint, Vector3>());
        float open = Open();
        Check(At("RightHandMiddle4").Y < At("RightHand").Y - 0.1f, "Hanging arms, straight fingers.");
        rig.Hands(HandShape.Fist, HandShape.Fist);
        rig.Pose(new Dictionary<Joint, Vector3>());
        Check(Open() < open * 0.65f, $"Makes a fist: {open} -> {Open()}.");
        Check(At("RightHandMiddle2").X < At("RightHandMiddle1").X && At("LeftHandMiddle2").X > At("LeftHandMiddle1").X, "Both hands close towards the body.");

        // Gestures.
        var motion = new HumanMotion(rig);
        motion.Update(0, 0, true, 0, 0);
        void Wait(float seconds)
        {
            for (float t = 0; t < seconds; t += 1 / 60f) motion.Update(1 / 60f, 0, true, 0, 0);
        }
        float all = motion.Play(HumanGesture.Wave);
        Wait(all / 2);
        Check(motion.Gesture == HumanGesture.Wave && At("RightHand").Y > At("RightArm").Y + 0.05f, $"Waves with a raised hand: {At("RightHand")}.");
        Wait(all / 2 + 1);
        Check(motion.Gesture == null && At("RightHand").Y < 1.1f, "Lets the arm down again.");
        motion.Idle = HumanIdle.Sit;
        Wait(1.5f);
        Check(MathF.Abs(At("LeftFoot").Y - 0.1f) < 0.02f && At("Hips").Y is > 0.5f and < 0.65f, $"Sits with the feet on the ground: {At("Hips").Y}.");
        motion.Idle = HumanIdle.Stand;
        motion.LookAt = new Vector3(3, 1.6f, -3);
        Wait(1.5f);
        var nose = skeleton.GetBoneGlobalPose(skeleton.FindBone("Head")).Basis * Vector3.Forward;
        Check(nose.X > 0.4f, $"Looks to the right: {nose}.");
        motion.LookAt = null;

        // Hair and cloth.
        var sway = new HumanSway(rig);
        Check(sway.Any, "Finds hair and cloth.");
        void Swing(float seconds, Vector3 speed)
        {
            for (float t = 0; t < seconds; t += 1 / 60f)
            {
                model.Position += speed / 60;
                motion.Update(1 / 60f, 0, true, 0, 0);
                sway.Update(1 / 60f);
            }
        }
        Swing(4, Vector3.Zero);
        float rest = At("Tail4").Z - At("Tail1").Z;
        Swing(0.5f, new Vector3(0, 0, -4));
        float flying = At("Tail4").Z - At("Tail1").Z;
        Check(flying > rest + 0.05f, $"Hair stays behind when running: {rest} -> {flying}.");
        Swing(4, Vector3.Zero);
        Check(MathF.Abs(At("Tail4").Z - At("Tail1").Z - rest) < 0.02f, $"And comes to rest: {At("Tail4").Z - At("Tail1").Z}.");
        Check(MathF.Abs(At("Tail2").DistanceTo(At("Tail1")) - 0.15f) < 0.001f, "Does not stretch.");
        sway.Wind = new Vector3(0, 0, 1);
        Swing(1, Vector3.Zero);
        Check(At("CoatBack2").Z - At("CoatBack1").Z > 0.08f, "Cloth blows in the wind.");
        world.QueueFree();
        yield return null;
    }

    private static IEnumerator Faces()
    {
        var folder = Path.Combine(Path.GetTempPath(), $"smartengine-faces-{System.Environment.ProcessId}");
        Directory.CreateDirectory(folder);
        try
        {
            void Draw(string name, Rect2I where, Color color)
            {
                var picture = Image.CreateEmpty(FaceSheet.Front.X, FaceSheet.Front.Y, false, Image.Format.Rgba8);
                picture.FillRect(where, color);
                picture.SavePng(Path.Combine(folder, name + ".png"));
            }
            Draw("eyes_shut", new Rect2I(200, 400, 600, 150), Colors.Red);
            Draw("eyes_half", new Rect2I(200, 420, 600, 130), Colors.Green);
            Draw("mouth_a", new Rect2I(400, 900, 200, 150), Colors.Blue);
            var sheet = FaceSheet.Load(FaceSheet.Read(folder)!.Save());
            var eyes = sheet.Part(FaceSheet.Eyes)!;
            Check(eyes.Shapes.Count == 2 && sheet.Part(FaceSheet.Brows) == null, "One cell for each picture.");
            Check(eyes.Place.HasPoint(new Vector2(1.15f, 400 / 1360f)) && eyes.Place.HasPoint(new Vector2(0.56f, 0.4f)), $"Large enough for all of them, and as one sees her: {eyes.Place}.");
            var pixels = sheet.Picture.GetImage();
            pixels.Decompress();
            var middle = (eyes.Shapes["shut"] + eyes.Size / 2) * pixels.GetSize();
            var color = pixels.GetPixelv((Vector2I)middle);
            Check(color.R > 0.8f && color.G < 0.2f && color.A > 0.9f, $"The picture is where it should be: {color}.");

            var skin = Toon.Create(ToonLook.Face);
            var face = new HumanFace([skin], sheet, "somebody");
            Vector2 Shown(string part) => skin.GetShaderParameter(part + "_now").AsVector2();
            Check(Shown("eyes").X < 0, "Without a picture the calm face is that of the model.");
            bool blinked = false;
            for (int i = 0; i < 600; i++)
            {
                face.Update(1 / 60f);
                blinked |= Shown("eyes") == eyes.Shapes["shut"];
            }
            Check(blinked && Shown("mouth").X < 0, "Blinks, with the mouth closed.");
            face.Talking = true;
            bool spoke = false;
            for (int i = 0; i < 60; i++)
            {
                face.Update(1 / 60f);
                spoke |= Shown("mouth").X >= 0;
            }
            Check(spoke, "Speaks.");
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
        yield return null;
    }
}
