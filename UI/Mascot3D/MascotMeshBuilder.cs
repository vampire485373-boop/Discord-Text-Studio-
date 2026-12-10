using System.Windows.Media;
using System.Windows.Media.Media3D;
using WpfColor = System.Windows.Media.Color;
using WpfColors = System.Windows.Media.Colors;

namespace DiscordTextStudio.UI.Mascot3D;

public sealed class MascotRig
{
    public Model3DGroup RootGroup { get; init; } = new();
    public TranslateTransform3D RootTranslate { get; init; } = new();
    public AxisAngleRotation3D RootYaw { get; init; } = new(new Vector3D(0, 1, 0), 0);
    public AxisAngleRotation3D RootTilt { get; init; } = new(new Vector3D(0, 0, 1), 0);

    public AxisAngleRotation3D HeadNod { get; init; } = new(new Vector3D(1, 0, 0), 0);
    public AxisAngleRotation3D HeadTurn { get; init; } = new(new Vector3D(0, 1, 0), 0);
    public AxisAngleRotation3D HeadTilt { get; init; } = new(new Vector3D(0, 0, 1), 0);

    public ScaleTransform3D LeftEyeScale { get; init; } = new(1, 1, 1);
    public ScaleTransform3D RightEyeScale { get; init; } = new(1, 1, 1);

    public AxisAngleRotation3D LeftTailSwing { get; init; } = new(new Vector3D(0, 0, 1), -12);
    public AxisAngleRotation3D RightTailSwing { get; init; } = new(new Vector3D(0, 0, 1), 12);

    public AxisAngleRotation3D LeftArmPitch { get; init; } = new(new Vector3D(1, 0, 0), 0);
    public AxisAngleRotation3D LeftArmRoll { get; init; } = new(new Vector3D(0, 0, 1), 18);

    public AxisAngleRotation3D RightArmPitch { get; init; } = new(new Vector3D(1, 0, 0), 0);
    public AxisAngleRotation3D RightArmRoll { get; init; } = new(new Vector3D(0, 0, 1), -18);

    public AxisAngleRotation3D LeftLegPitch { get; init; } = new(new Vector3D(1, 0, 0), 0);
    public AxisAngleRotation3D RightLegPitch { get; init; } = new(new Vector3D(1, 0, 0), 0);

    public AxisAngleRotation3D LeftWingFlap { get; init; } = new(new Vector3D(0, 1, 0), 18);
    public AxisAngleRotation3D RightWingFlap { get; init; } = new(new Vector3D(0, 1, 0), -18);

    public ScaleTransform3D HeldPlaneScale { get; init; } = new(0, 0, 0);
}

public static class MascotMeshBuilder
{
    public static MascotRig BuildVampireChibi()
    {
        var rig = new MascotRig();

        // Materials: Obsidian + Crimson Vampire Chibi Palette
        var skinMat = MakeMat("#FCE6D8", specular: 0.15);
        var blushMat = MakeMat("#F47286", specular: 0.05);
        var hairMat = MakeMat("#15141B", specular: 0.45);
        var crimsonMat = MakeMat("#E11D48", specular: 0.4, emissive: "#380512");
        var darkHoodieMat = MakeMat("#1B1C24", specular: 0.25);
        var eyeIrisMat = MakeMat("#DC2626", specular: 0.85, emissive: "#450A0A");
        var eyeWhiteMat = MakeMat("#FFFFFF", specular: 0.9, emissive: "#222222");
        var wingMat = MakeMat("#121218", specular: 0.35);

        // Root transform
        var rootTx = new Transform3DGroup();
        rootTx.Children.Add(new RotateTransform3D(rig.RootTilt));
        rootTx.Children.Add(new RotateTransform3D(rig.RootYaw));
        rootTx.Children.Add(rig.RootTranslate);
        rig.RootGroup.Transform = rootTx;

        // === TORSO & GOTHIC HOODIE-DRESS ===
        var bodyGroup = new Model3DGroup();
        // Upper torso
        bodyGroup.Children.Add(MakeModel(CreateCapsule(0.32, 0.28, 0.56, 20), darkHoodieMat, translate: new Vector3D(0, 0.25, 0)));
        // Crimson collar scarf / choker
        bodyGroup.Children.Add(MakeModel(CreateTaperedCylinder(0.33, 0.26, 0.14, 20), crimsonMat, translate: new Vector3D(0, 0.54, 0)));
        // Pleated gothic skirt
        bodyGroup.Children.Add(MakeModel(CreateTaperedCylinder(0.48, 0.31, 0.42, 24), darkHoodieMat, translate: new Vector3D(0, -0.05, 0)));
        // Crimson skirt hem trim
        bodyGroup.Children.Add(MakeModel(CreateTaperedCylinder(0.50, 0.47, 0.07, 24), crimsonMat, translate: new Vector3D(0, -0.24, 0)));

        // === BAT WINGS ON BACK ===
        var leftWing = MakeModel(CreateBatWingMesh(isRight: false), wingMat);
        leftWing.Transform = MakePivotTransform(new Point3D(-0.18, 0.35, -0.25), rig.LeftWingFlap);
        bodyGroup.Children.Add(leftWing);

        var rightWing = MakeModel(CreateBatWingMesh(isRight: true), wingMat);
        rightWing.Transform = MakePivotTransform(new Point3D(0.18, 0.35, -0.25), rig.RightWingFlap);
        bodyGroup.Children.Add(rightWing);

        // === LEGS & BOOTS ===
        var leftLeg = new Model3DGroup();
        leftLeg.Children.Add(MakeModel(CreateCapsule(0.11, 0.09, 0.42, 16), darkHoodieMat, translate: new Vector3D(0, -0.24, 0)));
        leftLeg.Children.Add(MakeModel(CreateCapsule(0.12, 0.13, 0.16, 16), crimsonMat, translate: new Vector3D(0, -0.45, 0.04)));
        leftLeg.Transform = MakePivotTransform(new Point3D(-0.17, -0.18, 0), rig.LeftLegPitch);
        bodyGroup.Children.Add(leftLeg);

        var rightLeg = new Model3DGroup();
        rightLeg.Children.Add(MakeModel(CreateCapsule(0.11, 0.09, 0.42, 16), darkHoodieMat, translate: new Vector3D(0, -0.24, 0)));
        rightLeg.Children.Add(MakeModel(CreateCapsule(0.12, 0.13, 0.16, 16), crimsonMat, translate: new Vector3D(0, -0.45, 0.04)));
        rightLeg.Transform = MakePivotTransform(new Point3D(0.17, -0.18, 0), rig.RightLegPitch);
        bodyGroup.Children.Add(rightLeg);

        // === ARMS ===
        var leftArm = new Model3DGroup();
        leftArm.Children.Add(MakeModel(CreateCapsule(0.095, 0.08, 0.44, 16), darkHoodieMat, translate: new Vector3D(0, -0.20, 0)));
        leftArm.Children.Add(MakeModel(CreateSphere(0.085, 14), skinMat, translate: new Vector3D(0, -0.45, 0)));
        leftArm.Transform = MakeDualPivotTransform(new Point3D(-0.34, 0.45, 0), rig.LeftArmPitch, rig.LeftArmRoll);
        bodyGroup.Children.Add(leftArm);

        var rightArm = new Model3DGroup();
        rightArm.Children.Add(MakeModel(CreateCapsule(0.095, 0.08, 0.44, 16), darkHoodieMat, translate: new Vector3D(0, -0.20, 0)));
        rightArm.Children.Add(MakeModel(CreateSphere(0.085, 14), skinMat, translate: new Vector3D(0, -0.45, 0)));

        // Held 3D Paper Airplane in right hand
        var heldPlane = MakeModel(CreatePaperAirplaneMesh(0.32), crimsonMat);
        var planeTx = new Transform3DGroup();
        planeTx.Children.Add(rig.HeldPlaneScale);
        planeTx.Children.Add(new RotateTransform3D(new AxisAngleRotation3D(new Vector3D(0, 1, 0), 25)));
        planeTx.Children.Add(new TranslateTransform3D(0.02, -0.48, 0.18));
        heldPlane.Transform = planeTx;
        rightArm.Children.Add(heldPlane);

        rightArm.Transform = MakeDualPivotTransform(new Point3D(0.34, 0.45, 0), rig.RightArmPitch, rig.RightArmRoll);
        bodyGroup.Children.Add(rightArm);

        // === HEAD GROUP (CHIBI PROPORTIONS) ===
        var headGroup = new Model3DGroup();
        // Smooth chibi head sphere
        headGroup.Children.Add(MakeModel(CreateSphere(0.56, 28), skinMat, translate: new Vector3D(0, 0.48, 0)));
        // Rosy blush cheeks
        headGroup.Children.Add(MakeModel(CreateSphere(0.085, 12), blushMat, translate: new Vector3D(-0.27, 0.34, 0.46), scale: new Vector3D(1.3, 0.65, 0.4)));
        headGroup.Children.Add(MakeModel(CreateSphere(0.085, 12), blushMat, translate: new Vector3D(0.27, 0.34, 0.46), scale: new Vector3D(1.3, 0.65, 0.4)));

        // Anime Ruby Eyes (with blink scale transform!)
        var leftEye = new Model3DGroup();
        leftEye.Children.Add(MakeModel(CreateSphere(0.115, 16), eyeIrisMat, scale: new Vector3D(0.95, 1.25, 0.45)));
        leftEye.Children.Add(MakeModel(CreateSphere(0.042, 12), eyeWhiteMat, translate: new Vector3D(0.035, 0.055, 0.045)));
        leftEye.Children.Add(MakeModel(CreateCapsule(0.022, 0.022, 0.22, 10), hairMat, translate: new Vector3D(0, 0.12, 0.02), rotateZ: 90));
        var leftEyeTx = new Transform3DGroup();
        leftEyeTx.Children.Add(rig.LeftEyeScale);
        leftEyeTx.Children.Add(new TranslateTransform3D(-0.20, 0.47, 0.49));
        leftEye.Transform = leftEyeTx;
        headGroup.Children.Add(leftEye);

        var rightEye = new Model3DGroup();
        rightEye.Children.Add(MakeModel(CreateSphere(0.115, 16), eyeIrisMat, scale: new Vector3D(0.95, 1.25, 0.45)));
        rightEye.Children.Add(MakeModel(CreateSphere(0.042, 12), eyeWhiteMat, translate: new Vector3D(0.035, 0.055, 0.045)));
        rightEye.Children.Add(MakeModel(CreateCapsule(0.022, 0.022, 0.22, 10), hairMat, translate: new Vector3D(0, 0.12, 0.02), rotateZ: 90));
        var rightEyeTx = new Transform3DGroup();
        rightEyeTx.Children.Add(rig.RightEyeScale);
        rightEyeTx.Children.Add(new TranslateTransform3D(0.20, 0.47, 0.49));
        rightEye.Transform = rightEyeTx;
        headGroup.Children.Add(rightEye);

        // Hair cap & anime bangs
        headGroup.Children.Add(MakeModel(CreateSphere(0.60, 28), hairMat, translate: new Vector3D(0, 0.56, -0.04), scale: new Vector3D(1.02, 0.98, 1.02)));
        // Front bangs strands
        headGroup.Children.Add(MakeModel(CreateTaperedCylinder(0.02, 0.16, 0.42, 12), hairMat, translate: new Vector3D(-0.24, 0.65, 0.44), rotateZ: 18));
        headGroup.Children.Add(MakeModel(CreateTaperedCylinder(0.02, 0.17, 0.40, 12), hairMat, translate: new Vector3D(0.0, 0.68, 0.47), rotateZ: -4));
        headGroup.Children.Add(MakeModel(CreateTaperedCylinder(0.02, 0.16, 0.42, 12), hairMat, translate: new Vector3D(0.24, 0.65, 0.44), rotateZ: -18));

        // Ahoge (cute top hair sprout)
        headGroup.Children.Add(MakeModel(CreateTaperedCylinder(0.015, 0.055, 0.28, 10), hairMat, translate: new Vector3D(0.04, 1.18, 0.02), rotateZ: -26));

        // Left & Right Articulated Twintails + Crimson Ribbons
        var leftTail = new Model3DGroup();
        leftTail.Children.Add(MakeModel(CreateSphere(0.11, 14), crimsonMat, translate: new Vector3D(0, 0, 0)));
        leftTail.Children.Add(MakeModel(CreateTaperedCylinder(0.05, 0.16, 0.88, 16), hairMat, translate: new Vector3D(-0.08, -0.44, -0.05), rotateZ: -10));
        leftTail.Transform = MakePivotTransform(new Point3D(-0.56, 0.62, -0.10), rig.LeftTailSwing);
        headGroup.Children.Add(leftTail);

        var rightTail = new Model3DGroup();
        rightTail.Children.Add(MakeModel(CreateSphere(0.11, 14), crimsonMat, translate: new Vector3D(0, 0, 0)));
        rightTail.Children.Add(MakeModel(CreateTaperedCylinder(0.05, 0.16, 0.88, 16), hairMat, translate: new Vector3D(0.08, -0.44, -0.05), rotateZ: 10));
        rightTail.Transform = MakePivotTransform(new Point3D(0.56, 0.62, -0.10), rig.RightTailSwing);
        headGroup.Children.Add(rightTail);

        // Head pivot transform
        var headTx = new Transform3DGroup();
        headTx.Children.Add(new RotateTransform3D(rig.HeadTilt));
        headTx.Children.Add(new RotateTransform3D(rig.HeadNod));
        headTx.Children.Add(new RotateTransform3D(rig.HeadTurn));
        headTx.Children.Add(new TranslateTransform3D(0, 0.54, 0));
        headGroup.Transform = headTx;

        bodyGroup.Children.Add(headGroup);
        rig.RootGroup.Children.Add(bodyGroup);
        return rig;
    }

    public static Model3DGroup BuildStandalonePaperAirplane(double scale = 1.0)
    {
        var grp = new Model3DGroup();
        var bodyMat = MakeMat("#E11D48", specular: 0.65, emissive: "#4C0519");
        var wingTrimMat = MakeMat("#FB7185", specular: 0.7, emissive: "#3F0B1B");

        grp.Children.Add(MakeModel(CreatePaperAirplaneMesh(scale), bodyMat));
        grp.Children.Add(MakeModel(CreatePaperAirplaneFinMesh(scale), wingTrimMat));
        return grp;
    }

    public static (Model3DGroup Group, AxisAngleRotation3D LeftWing, AxisAngleRotation3D RightWing) BuildShadowBat(double scale = 0.28)
    {
        var grp = new Model3DGroup();
        var batMat = MakeMat("#14131B", specular: 0.35, emissive: "#2D0614");
        var eyeMat = MakeMat("#FB7185", specular: 0.9, emissive: "#E11D48");

        // Tiny body
        grp.Children.Add(MakeModel(CreateSphere(0.18 * scale, 10), batMat));
        grp.Children.Add(MakeModel(CreateSphere(0.045 * scale, 8), eyeMat, translate: new Vector3D(-0.06 * scale, 0.04 * scale, 0.16 * scale)));
        grp.Children.Add(MakeModel(CreateSphere(0.045 * scale, 8), eyeMat, translate: new Vector3D(0.06 * scale, 0.04 * scale, 0.16 * scale)));

        var leftRot = new AxisAngleRotation3D(new Vector3D(0, 1, 0), 20);
        var rightRot = new AxisAngleRotation3D(new Vector3D(0, 1, 0), -20);

        var lw = MakeModel(CreateBatWingMesh(isRight: false), batMat);
        lw.Transform = new Transform3DGroup
        {
            Children =
            {
                new ScaleTransform3D(scale, scale, scale),
                new RotateTransform3D(leftRot),
                new TranslateTransform3D(-0.10 * scale, 0, 0)
            }
        };
        var rw = MakeModel(CreateBatWingMesh(isRight: true), batMat);
        rw.Transform = new Transform3DGroup
        {
            Children =
            {
                new ScaleTransform3D(scale, scale, scale),
                new RotateTransform3D(rightRot),
                new TranslateTransform3D(0.10 * scale, 0, 0)
            }
        };

        grp.Children.Add(lw);
        grp.Children.Add(rw);
        return (grp, leftRot, rightRot);
    }

    private static MaterialGroup MakeMat(string hex, double specular = 0.25, string? emissive = null)
    {
        var color = (WpfColor)System.Windows.Media.ColorConverter.ConvertFromString(hex);
        var group = new MaterialGroup();
        group.Children.Add(new DiffuseMaterial(new SolidColorBrush(color)));
        if (specular > 0)
        {
            var specColor = WpfColor.FromArgb((byte)(specular * 255), 255, 255, 255);
            group.Children.Add(new SpecularMaterial(new SolidColorBrush(specColor), 36));
        }
        if (!string.IsNullOrEmpty(emissive))
        {
            var emColor = (WpfColor)System.Windows.Media.ColorConverter.ConvertFromString(emissive);
            group.Children.Add(new EmissiveMaterial(new SolidColorBrush(emColor)));
        }
        group.Freeze();
        return group;
    }

    private static GeometryModel3D MakeModel(
        MeshGeometry3D mesh,
        Material mat,
        Vector3D? translate = null,
        Vector3D? scale = null,
        double rotateZ = 0)
    {
        var m = new GeometryModel3D(mesh, mat) { BackMaterial = mat };
        if (translate.HasValue || scale.HasValue || rotateZ != 0)
        {
            var tx = new Transform3DGroup();
            if (scale.HasValue) tx.Children.Add(new ScaleTransform3D(scale.Value.X, scale.Value.Y, scale.Value.Z));
            if (rotateZ != 0) tx.Children.Add(new RotateTransform3D(new AxisAngleRotation3D(new Vector3D(0, 0, 1), rotateZ)));
            if (translate.HasValue) tx.Children.Add(new TranslateTransform3D(translate.Value));
            m.Transform = tx;
        }
        return m;
    }

    private static Transform3DGroup MakePivotTransform(Point3D pivot, AxisAngleRotation3D rot)
    {
        var g = new Transform3DGroup();
        g.Children.Add(new RotateTransform3D(rot));
        g.Children.Add(new TranslateTransform3D(pivot.X, pivot.Y, pivot.Z));
        return g;
    }

    private static Transform3DGroup MakeDualPivotTransform(Point3D pivot, AxisAngleRotation3D rot1, AxisAngleRotation3D rot2)
    {
        var g = new Transform3DGroup();
        g.Children.Add(new RotateTransform3D(rot1));
        g.Children.Add(new RotateTransform3D(rot2));
        g.Children.Add(new TranslateTransform3D(pivot.X, pivot.Y, pivot.Z));
        return g;
    }

    private static MeshGeometry3D CreateSphere(double radius, int segments)
    {
        var mesh = new MeshGeometry3D();
        int stacks = segments;
        int slices = segments;

        for (int i = 0; i <= stacks; i++)
        {
            double phi = Math.PI * i / stacks;
            double y = Math.Cos(phi);
            double r = Math.Sin(phi);

            for (int j = 0; j <= slices; j++)
            {
                double theta = 2 * Math.PI * j / slices;
                double x = r * Math.Cos(theta);
                double z = r * Math.Sin(theta);
                mesh.Positions.Add(new Point3D(x * radius, y * radius, z * radius));
                mesh.Normals.Add(new Vector3D(x, y, z));
            }
        }

        for (int i = 0; i < stacks; i++)
        {
            for (int j = 0; j < slices; j++)
            {
                int a = i * (slices + 1) + j;
                int b = a + slices + 1;
                mesh.TriangleIndices.Add(a);
                mesh.TriangleIndices.Add(b);
                mesh.TriangleIndices.Add(a + 1);

                mesh.TriangleIndices.Add(a + 1);
                mesh.TriangleIndices.Add(b);
                mesh.TriangleIndices.Add(b + 1);
            }
        }

        mesh.Freeze();
        return mesh;
    }

    private static MeshGeometry3D CreateTaperedCylinder(double bottomRadius, double topRadius, double height, int slices)
    {
        var mesh = new MeshGeometry3D();
        double halfH = height / 2.0;

        for (int i = 0; i <= 1; i++)
        {
            double y = i == 0 ? -halfH : halfH;
            double r = i == 0 ? bottomRadius : topRadius;
            for (int j = 0; j <= slices; j++)
            {
                double theta = 2 * Math.PI * j / slices;
                double nx = Math.Cos(theta);
                double nz = Math.Sin(theta);
                mesh.Positions.Add(new Point3D(nx * r, y, nz * r));
                mesh.Normals.Add(new Vector3D(nx, 0.15, nz));
            }
        }

        for (int j = 0; j < slices; j++)
        {
            int a = j;
            int b = j + slices + 1;
            mesh.TriangleIndices.Add(a);
            mesh.TriangleIndices.Add(b);
            mesh.TriangleIndices.Add(a + 1);

            mesh.TriangleIndices.Add(a + 1);
            mesh.TriangleIndices.Add(b);
            mesh.TriangleIndices.Add(b + 1);
        }

        mesh.Freeze();
        return mesh;
    }

    private static MeshGeometry3D CreateCapsule(double bottomRadius, double topRadius, double height, int slices) =>
        CreateTaperedCylinder(bottomRadius, topRadius, height, slices);

    private static MeshGeometry3D CreateBatWingMesh(bool isRight)
    {
        double dir = isRight ? 1.0 : -1.0;
        var mesh = new MeshGeometry3D();
        mesh.Positions.Add(new Point3D(0, 0, 0));                  // 0 root
        mesh.Positions.Add(new Point3D(dir * 0.52, 0.34, -0.08));  // 1 top tip
        mesh.Positions.Add(new Point3D(dir * 0.62, -0.08, -0.10)); // 2 mid tip
        mesh.Positions.Add(new Point3D(dir * 0.28, -0.22, -0.05)); // 3 bottom scallop

        if (isRight)
        {
            mesh.TriangleIndices = [0, 1, 2, 0, 2, 3];
        }
        else
        {
            mesh.TriangleIndices = [0, 2, 1, 0, 3, 2];
        }
        mesh.Freeze();
        return mesh;
    }

    private static MeshGeometry3D CreatePaperAirplaneMesh(double s)
    {
        var mesh = new MeshGeometry3D();
        // Nose points toward +Z
        mesh.Positions.Add(new Point3D(0, 0, 0.65 * s));        // 0 Nose
        mesh.Positions.Add(new Point3D(-0.42 * s, 0.06 * s, -0.45 * s)); // 1 Left wing tip
        mesh.Positions.Add(new Point3D(0.42 * s, 0.06 * s, -0.45 * s));  // 2 Right wing tip
        mesh.Positions.Add(new Point3D(0, 0.02 * s, -0.35 * s)); // 3 Center crease
        mesh.Positions.Add(new Point3D(0, -0.16 * s, -0.35 * s)); // 4 Bottom keel

        mesh.TriangleIndices =
        [
            0, 1, 3, // Left wing
            0, 3, 2, // Right wing
            0, 3, 4  // Keel
        ];
        mesh.Freeze();
        return mesh;
    }

    private static MeshGeometry3D CreatePaperAirplaneFinMesh(double s)
    {
        var mesh = new MeshGeometry3D();
        mesh.Positions.Add(new Point3D(0, 0, 0.65 * s));
        mesh.Positions.Add(new Point3D(-0.14 * s, 0.04 * s, -0.38 * s));
        mesh.Positions.Add(new Point3D(0.14 * s, 0.04 * s, -0.38 * s));
        mesh.TriangleIndices = [0, 1, 2];
        mesh.Freeze();
        return mesh;
    }
}
