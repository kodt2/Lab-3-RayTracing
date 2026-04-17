using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using OpenTK.Windowing.Common;
using OpenTK.Windowing.Desktop;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;

abstract class SceneObject
{
    public required Material Material { get; init; }

    public abstract float? HitDistance(Ray ray);
    public abstract Vector3 HitNormal(Vector3 hitPoint);
}

sealed class Sphere : SceneObject
{
    private readonly Vector3 _position;
    private readonly float _radius;

    public Sphere(Material material, float x = 0, float y = 0, float z = 0, float radius = 1)
    {
        Material = material;
        _position = new Vector3(x, y, z);
        _radius = radius;
    }

    public override float? HitDistance(Ray ray)
    {
        const float epsilon = 1e-4f;

        Vector3 toCenter = ray.Position - _position;
        float a = Vector3.Dot(ray.Direction, ray.Direction);
        float b = 2f * Vector3.Dot(ray.Direction, toCenter);
        float c = Vector3.Dot(toCenter, toCenter) - _radius * _radius;

        float discriminant = b * b - 4f * a * c;
        if (discriminant < 0f)
        {
            return null;
        }

        float sqrtDiscriminant = MathF.Sqrt(discriminant);
        float t1 = (-b - sqrtDiscriminant) / (2f * a);
        float t2 = (-b + sqrtDiscriminant) / (2f * a);

        if (t1 >= epsilon && t2 >= epsilon) return MathF.Min(t1, t2);
        if (t1 >= epsilon) return t1;
        if (t2 >= epsilon) return t2;

        return null;
    }

    public override Vector3 HitNormal(Vector3 hitPoint)
    {
        return Vector3.Normalize(hitPoint - _position);
    }
}

sealed class Plane : SceneObject
{
    private readonly Vector3 _position;
    private readonly Vector3 _normal;
    private readonly float _sizeX;
    private readonly float _sizeZ;

    public Plane(
        Material material,
        float x = 0,
        float y = 0,
        float z = 0,
        float rotXDegrees = 0,
        float rotYDegrees = 0,
        float rotZDegrees = 0,
        float sizeX = 1,
        float sizeZ = 1)
    {
        Material = material;
        _position = new Vector3(x, y, z);
        _sizeX = sizeX;
        _sizeZ = sizeZ;

        float toRadians = MathF.PI / 180f;
        Matrix4 rotation =
            Matrix4.CreateRotationX(rotXDegrees * toRadians) *
            Matrix4.CreateRotationY(rotYDegrees * toRadians) *
            Matrix4.CreateRotationZ(rotZDegrees * toRadians);

        _normal = Vector3.Normalize(Vector3.TransformNormal(Vector3.UnitY, rotation));
    }

    public override float? HitDistance(Ray ray)
    {
        const float epsilon = 1e-3f;

        float denominator = Vector3.Dot(_normal, ray.Direction);
        if (MathF.Abs(denominator) < epsilon)
        {
            return null;
        }

        float t = Vector3.Dot(_position - ray.Position, _normal) / denominator;
        if (t < epsilon)
        {
            return null;
        }

        Vector3 hitPoint = ray.GetPointAt(t);
        Vector3 local = hitPoint - _position;

        Vector3 planeRight = Vector3.Cross(_normal, Vector3.UnitY);
        if (planeRight.LengthSquared < epsilon)
        {
            planeRight = Vector3.Cross(_normal, Vector3.UnitX);
        }

        planeRight = Vector3.Normalize(planeRight);
        Vector3 planeForward = Vector3.Normalize(Vector3.Cross(planeRight, _normal));

        float xDistance = Vector3.Dot(local, planeRight);
        float zDistance = Vector3.Dot(local, planeForward);

        bool outsideBounds = MathF.Abs(xDistance) > _sizeX / 2f || MathF.Abs(zDistance) > _sizeZ / 2f;
        return outsideBounds ? null : t;
    }

    public override Vector3 HitNormal(Vector3 _) => _normal;
}

sealed class Material
{
    public Material(
        Color color,
        float roughness = 0f,
        float transparency = 0f,
        float metalness = 0f,
        float refractionIndex = 1f)
    {
        Color = color;
        Roughness = roughness;
        Transparency = transparency;
        Metalness = metalness;
        RefractionIndex = refractionIndex;
    }

    public Color Color { get; }
    public float Roughness { get; }
    public float Transparency { get; }
    public float Metalness { get; }
    public float RefractionIndex { get; }
}

static class Materials
{
    public static readonly Material WhiteDiffuse = new(new Color(1f, 1f, 1f), roughness: 1f);
    public static readonly Material Glass = new(new Color(1f, 1f, 1f), metalness: 0.5f, transparency: 1f, refractionIndex: 1.5f);
    public static readonly Material Gold = new(new Color(1f, 0.843f, 0f), roughness: 0.2f, metalness: 0.5f);
}

sealed class DotLight
{
    public DotLight(float x = 0, float y = 0, float z = 0, float r = 1, float g = 1, float b = 1, float intensity = 1)
    {
        Position = new Vector3(x, y, z);
        Color = new Color(r, g, b);
        Intensity = intensity;
    }

    public Vector3 Position { get; }
    public Color Color { get; }
    public float Intensity { get; }
}

sealed class Ray
{
    public Ray(Vector3 position, Vector3 direction)
    {
        Position = position;
        Direction = Vector3.Normalize(direction);
    }

    public Vector3 Position { get; }
    public Vector3 Direction { get; }

    public Vector3 GetPointAt(float distance) => Position + Direction * distance;

    public List<Ray> Reflect(Vector3 hitPoint, Vector3 normal, float roughness, int additionalSamples)
    {
        var result = new List<Ray>();
        Vector3 normalizedNormal = Vector3.Normalize(normal);

        Vector3 reflectedDirection = Vector3.Normalize(Direction - 2 * Vector3.Dot(Direction, normalizedNormal) * normalizedNormal);
        const float bias = 0.001f;
        Vector3 reflectedOrigin = hitPoint + normalizedNormal * bias;

        result.Add(new Ray(reflectedOrigin, reflectedDirection));

        if (roughness <= 0.001f || additionalSamples <= 0)
        {
            return result;
        }

        float maxAngle = roughness * 0.5f * MathF.PI;
        Random random = new();

        for (int i = 0; i < additionalSamples; i++)
        {
            Vector3 sampledDirection = SampleCone(reflectedDirection, maxAngle, random);
            result.Add(new Ray(reflectedOrigin, sampledDirection));
        }

        return result;
    }

    public Ray? Refract(Vector3 hitPoint, Vector3 normal, float refractionIndex)
    {
        float relativeIndex = refractionIndex;
        float cosAngle = Vector3.Dot(Direction, normal);
        const float epsilon = 0.01f;

        bool inside = false;
        Vector3 adjustedNormal = normal;

        if (cosAngle > 0f)
        {
            adjustedNormal = -adjustedNormal;
            relativeIndex = 1 / relativeIndex;
            inside = true;
        }
        else
        {
            cosAngle = -cosAngle;
        }

        float discriminant = 1 - relativeIndex * relativeIndex * (1 - cosAngle * cosAngle);
        if (discriminant < 0f)
        {
            return null;
        }

        Vector3 refractionDirection = Vector3.Normalize(
            Direction * relativeIndex +
            (relativeIndex * cosAngle - MathF.Sqrt(discriminant)) * adjustedNormal);

        Vector3 shiftedPosition = hitPoint + (inside ? adjustedNormal : -adjustedNormal) * epsilon;
        return new Ray(shiftedPosition, refractionDirection);
    }

    private static Vector3 SampleCone(Vector3 direction, float maxAngle, Random random)
    {
        float cosTheta = (float)Math.Cos(maxAngle * random.NextDouble());
        float sinTheta = (float)Math.Sqrt(1 - cosTheta * cosTheta);
        float phi = 2.0f * MathF.PI * (float)random.NextDouble();

        Vector3 w = Vector3.Normalize(direction);
        Vector3 u = Vector3.Normalize(Vector3.Cross(Math.Abs(w.X) > 0.1f ? Vector3.UnitY : Vector3.UnitX, w));
        Vector3 v = Vector3.Cross(w, u);

        Vector3 sampleDirection =
            sinTheta * (float)Math.Cos(phi) * u +
            sinTheta * (float)Math.Sin(phi) * v +
            cosTheta * w;

        return Vector3.Normalize(sampleDirection);
    }
}

public sealed class Color
{
    public Color(float r, float g, float b)
    {
        R = r;
        G = g;
        B = b;
    }

    public float R { get; }
    public float G { get; }
    public float B { get; }

    public static Color operator +(Color left, Color right)
        => new(Math.Clamp(left.R + right.R, 0, 1), Math.Clamp(left.G + right.G, 0, 1), Math.Clamp(left.B + right.B, 0, 1));

    public static Color operator -(Color left, Color right)
        => new(Math.Clamp(left.R - right.R, 0, 1), Math.Clamp(left.G - right.G, 0, 1), Math.Clamp(left.B - right.B, 0, 1));

    public static Color operator *(Color left, float right)
        => new(Math.Clamp(left.R * right, 0, 1), Math.Clamp(left.G * right, 0, 1), Math.Clamp(left.B * right, 0, 1));

    public static Color operator *(Color left, Color right)
        => new(Math.Clamp(left.R * right.R, 0, 1), Math.Clamp(left.G * right.G, 0, 1), Math.Clamp(left.B * right.B, 0, 1));
}

static class RayTracer
{
    public static Color TraceRay(Ray currentRay, List<SceneObject> objects, List<DotLight> lights, int depth = 3)
    {
        if (depth <= 0)
        {
            return new Color(0, 0, 0);
        }

        if (!TryFindNearestHit(currentRay, objects, out SceneObject? nearestObject, out float hitDistance))
        {
            return new Color(0, 0, 0);
        }

        Vector3 hitPoint = currentRay.GetPointAt(hitDistance);
        Vector3 hitNormal = nearestObject!.HitNormal(hitPoint);
        Material material = nearestObject.Material;

        NormalizeMaterialWeights(material, out float transparency, out float metalness);

        Color fresnel = CalculateFresnel(currentRay.Direction, hitNormal, material.Metalness, material.Color);
        Color localColor = ComputeLocalLighting(currentRay, hitPoint, hitNormal, material, fresnel, objects, lights);

        List<Ray> reflectedRays = currentRay.Reflect(hitPoint, hitNormal, material.Roughness, (depth - 1) * 2);
        Color reflectedColor = AverageReflections(reflectedRays, objects, lights, depth - 1) * fresnel;

        Ray? refractedRay = currentRay.Refract(hitPoint, hitNormal, material.RefractionIndex);
        Color refractedColor = refractedRay is null
            ? reflectedColor
            : TraceRay(refractedRay, objects, lights, depth - 1);

        const float brightness = 2f;
        Color result =
            localColor * (1 - metalness - transparency) +
            reflectedColor * metalness +
            refractedColor * transparency;

        return result * brightness;
    }

    private static bool TryFindNearestHit(Ray ray, IEnumerable<SceneObject> objects, out SceneObject? nearestObject, out float minDistance)
    {
        nearestObject = null;
        minDistance = float.MaxValue;

        foreach (SceneObject sceneObject in objects)
        {
            float? distance = sceneObject.HitDistance(ray);
            if (distance is null || distance >= minDistance)
            {
                continue;
            }

            minDistance = distance.Value;
            nearestObject = sceneObject;
        }

        return nearestObject is not null;
    }

    private static void NormalizeMaterialWeights(Material material, out float transparency, out float metalness)
    {
        transparency = material.Transparency;
        metalness = material.Metalness;

        float sum = transparency + metalness;
        if (sum <= 1f)
        {
            return;
        }

        transparency /= sum;
        metalness /= sum;
    }

    private static Color CalculateFresnel(Vector3 rayDirection, Vector3 normal, float metalness, Color materialColor)
    {
        Color f004 = new(0.01f, 0.01f, 0.01f);
        Color white = new(1, 1, 1);

        Color f0 = materialColor * metalness + f004 * (1 - metalness);
        float factor = MathF.Pow(1 - Vector3.Dot(rayDirection, normal), 5);

        return f0 + (white - f0) * factor;
    }

    private static Color ComputeLocalLighting(
        Ray currentRay,
        Vector3 hitPoint,
        Vector3 hitNormal,
        Material material,
        Color fresnel,
        List<SceneObject> objects,
        List<DotLight> lights)
    {
        Color white = new(1, 1, 1);
        Color localColor = new(0, 0, 0);

        foreach (DotLight light in lights)
        {
            Vector3 toLight = light.Position - hitPoint;
            float maxDistance = toLight.Length;
            Ray lightRay = new(hitPoint, toLight);

            if (IsOccluded(lightRay, maxDistance, objects))
            {
                continue;
            }

            float diffuseFactor = Math.Max(0, Vector3.Dot(hitNormal, lightRay.Direction));
            float attenuation = 1.0f / Math.Max(0.0001f, maxDistance * maxDistance);
            Color diffuse = material.Color * light.Color * light.Intensity * diffuseFactor * attenuation * (white - fresnel);

            Vector3 viewDirection = -currentRay.Direction;
            Vector3 halfVector = Vector3.Normalize(lightRay.Direction + viewDirection);
            float specAngle = Math.Max(0, Vector3.Dot(hitNormal, halfVector));
            float shininess = 8 + (128 - 8) * (1 - material.Roughness);
            float specularFactor = MathF.Pow(specAngle, shininess);
            Color specular = fresnel * light.Color * light.Intensity * specularFactor * attenuation;

            localColor += diffuse + specular;
        }

        Color ambient = material.Color * 0.15f;
        return localColor + ambient;
    }

    private static bool IsOccluded(Ray lightRay, float maxDistance, IEnumerable<SceneObject> objects)
    {
        foreach (SceneObject sceneObject in objects)
        {
            float? distance = sceneObject.HitDistance(lightRay);
            if (distance is not null && distance < maxDistance)
            {
                return true;
            }
        }

        return false;
    }

    private static Color AverageReflections(List<Ray> reflectedRays, List<SceneObject> objects, List<DotLight> lights, int depth)
    {
        float red = 0;
        float green = 0;
        float blue = 0;

        foreach (Ray ray in reflectedRays)
        {
            Color color = TraceRay(ray, objects, lights, depth);
            red += color.R;
            green += color.G;
            blue += color.B;
        }

        float count = reflectedRays.Count;
        return new Color(red / count, green / count, blue / count);
    }
}

static class Program
{
    private const int ImageWidth = 1000;
    private const int ImageHeight = 1000;
    private const string OutputImagePath = "render.jpg";

    public static void Main()
    {
        var (objects, lights) = BuildScene();

        Stopwatch stopwatch = Stopwatch.StartNew();
        using Image<Rgb24> image = RenderImage(objects, lights);
        stopwatch.Stop();

        Console.WriteLine($"Время рендеринга: {stopwatch.ElapsedMilliseconds} мс ({stopwatch.Elapsed}).");

        image.SaveAsJpeg(OutputImagePath);

        using var window = new GameWindowRenderer(new NativeWindowSettings
        {
            Size = new Vector2i(ImageWidth, ImageHeight),
            Title = "OpenGL Image Display",
        });

        window.Run();
    }

    private static Image<Rgb24> RenderImage(List<SceneObject> objects, List<DotLight> lights)
    {
        const float fovX = 55f;
        const float fovY = 55f;

        Vector3 cameraPosition = new(3.5f, 3.5f, -3.5f);
        Vector3 lookAt = new(-0.5f, -0.5f, 0f);
        Vector3 up = Vector3.UnitY;

        Vector3 forward = Vector3.Normalize(lookAt - cameraPosition);
        Vector3 right = Vector3.Normalize(Vector3.Cross(forward, up));
        Vector3 cameraUp = Vector3.Cross(right, forward);

        float tanHalfFovX = MathF.Tan(fovX * 0.5f * MathF.PI / 180f);
        float tanHalfFovY = MathF.Tan(fovY * 0.5f * MathF.PI / 180f);

        var image = new Image<Rgb24>(ImageWidth, ImageHeight);

        Parallel.For(0, ImageHeight, y =>
        {
            for (int x = 0; x < ImageWidth; x++)
            {
                float px = (2f * (x + 0.5f) / ImageWidth - 1f) * tanHalfFovX;
                float py = (1f - 2f * (y + 0.5f) / ImageHeight) * tanHalfFovY;

                Vector3 rayDirection = Vector3.Normalize(right * px + cameraUp * py + forward);
                Ray primaryRay = new(cameraPosition, rayDirection);

                Color color = RayTracer.TraceRay(primaryRay, objects, lights, depth: 4);
                image[x, y] = new Rgb24(
                    (byte)(Math.Clamp(color.R, 0, 1) * 255),
                    (byte)(Math.Clamp(color.G, 0, 1) * 255),
                    (byte)(Math.Clamp(color.B, 0, 1) * 255));
            }
        });

        return image;
    }

    private static (List<SceneObject> Objects, List<DotLight> Lights) BuildScene()
    {
        var objects = new List<SceneObject>
        {
            new Sphere(new Material(new Color(1, 1, 1), roughness: 0f, metalness: 0.7f), z: 3),
            new Sphere(new Material(new Color(1, 0, 0), roughness: 0f, metalness: 0.5f), y: 2, z: 3, radius: 0.5f),
            new Sphere(Materials.Gold, z: 0, radius: 0.5f),
            new Sphere(Materials.Glass, z: -2, radius: 0.9f),
            new Plane(new Material(new Color(0.3f, 0.3f, 0.3f), roughness: 1, refractionIndex: 1), y: -4, sizeX: 20, sizeZ: 20),
            new Plane(Materials.WhiteDiffuse, y: 4, rotXDegrees: 180, sizeX: 8, sizeZ: 8),
            new Plane(Materials.WhiteDiffuse, z: 4, rotXDegrees: 270, sizeX: 8, sizeZ: 8),
            new Plane(Materials.WhiteDiffuse, x: 4, rotZDegrees: 90, sizeX: 8, sizeZ: 8),
            new Plane(Materials.WhiteDiffuse, x: -4, rotZDegrees: 270, sizeX: 8, sizeZ: 8),
            new Plane(Materials.WhiteDiffuse, z: -4, rotXDegrees: 90, sizeX: 8, sizeZ: 8),
        };

        var lights = new List<DotLight>
        {
            new(y: 3, intensity: 1),
            new(x: 2, y: 0, z: 3, g: 1, intensity: 1),
            new(y: 3, intensity: 1),
            new(y: -3, z: 3, r: 1, g: 0, b: 0, intensity: 1),
            new(y: -3, g: 1, intensity: 1),
            new(y: -3, z: -3, b: 1, intensity: 1),
            new(x: -3f, y: -1, z: 2.2f, r: 1, g: 0, b: 0, intensity: 1),
            new(x: -3f, y: -1, z: 1.7f, r: 0, g: 1, b: 0, intensity: 1),
            new(x: -3f, y: -1, z: 1.2f, r: 0, g: 0, b: 1, intensity: 1),
        };

        return (objects, lights);
    }
}

sealed class GameWindowRenderer : GameWindow
{
    private int _texture;
    private int _quadVao;
    private int _quadVbo;
    private int _shader;

    public GameWindowRenderer(NativeWindowSettings settings)
        : base(GameWindowSettings.Default, settings)
    {
    }

    protected override void OnLoad()
    {
        base.OnLoad();

        using Image<Rgb24> image = Image.Load<Rgb24>("render.jpg");
        _texture = LoadTexture(image);

        float[] quadVertices =
        {
            // positions  // texCoords
            -1f,  1f, 0f, 1f,
            -1f, -1f, 0f, 0f,
             1f, -1f, 1f, 0f,
            -1f,  1f, 0f, 1f,
             1f, -1f, 1f, 0f,
             1f,  1f, 1f, 1f,
        };

        _quadVao = GL.GenVertexArray();
        _quadVbo = GL.GenBuffer();

        GL.BindVertexArray(_quadVao);
        GL.BindBuffer(BufferTarget.ArrayBuffer, _quadVbo);
        GL.BufferData(BufferTarget.ArrayBuffer, quadVertices.Length * sizeof(float), quadVertices, BufferUsageHint.StaticDraw);

        GL.EnableVertexAttribArray(0);
        GL.VertexAttribPointer(0, 2, VertexAttribPointerType.Float, false, 4 * sizeof(float), 0);

        GL.EnableVertexAttribArray(1);
        GL.VertexAttribPointer(1, 2, VertexAttribPointerType.Float, false, 4 * sizeof(float), 2 * sizeof(float));

        _shader = ShaderHelper.CreateSimpleShader();
        GL.UseProgram(_shader);
    }

    protected override void OnRenderFrame(FrameEventArgs args)
    {
        base.OnRenderFrame(args);

        GL.Clear(ClearBufferMask.ColorBufferBit);
        GL.UseProgram(_shader);
        GL.BindVertexArray(_quadVao);
        GL.BindTexture(TextureTarget.Texture2D, _texture);
        GL.DrawArrays(PrimitiveType.Triangles, 0, 6);

        SwapBuffers();
    }

    private static int LoadTexture(Image<Rgb24> image)
    {
        int texture = GL.GenTexture();
        GL.BindTexture(TextureTarget.Texture2D, texture);

        byte[] pixels = new byte[image.Width * image.Height * 3];
        image.CopyPixelDataTo(pixels);

        GL.TexImage2D(
            TextureTarget.Texture2D,
            level: 0,
            internalformat: PixelInternalFormat.Rgb,
            width: image.Width,
            height: image.Height,
            border: 0,
            format: PixelFormat.Rgb,
            type: PixelType.UnsignedByte,
            pixels: pixels);

        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Linear);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Linear);

        return texture;
    }
}

static class ShaderHelper
{
    public static int CreateSimpleShader()
    {
        const string vertexShaderSource = @"
        #version 330 core
        layout(location = 0) in vec2 aPos;
        layout(location = 1) in vec2 aTex;
        out vec2 TexCoord;
        void main()
        {
            gl_Position = vec4(aPos, 0.0, 1.0);
            TexCoord = aTex;
        }";

        const string fragmentShaderSource = @"
        #version 330 core
        out vec4 FragColor;
        in vec2 TexCoord;
        uniform sampler2D screenTexture;
        void main()
        {
            FragColor = texture(screenTexture, TexCoord);
        }";

        int vertexShader = CompileShader(vertexShaderSource, ShaderType.VertexShader);
        int fragmentShader = CompileShader(fragmentShaderSource, ShaderType.FragmentShader);

        int shaderProgram = GL.CreateProgram();
        GL.AttachShader(shaderProgram, vertexShader);
        GL.AttachShader(shaderProgram, fragmentShader);
        GL.LinkProgram(shaderProgram);

        GL.DeleteShader(vertexShader);
        GL.DeleteShader(fragmentShader);

        return shaderProgram;
    }

    private static int CompileShader(string source, ShaderType type)
    {
        int shader = GL.CreateShader(type);
        GL.ShaderSource(shader, source);
        GL.CompileShader(shader);

        GL.GetShader(shader, ShaderParameter.CompileStatus, out int status);
        if (status == 0)
        {
            string log = GL.GetShaderInfoLog(shader);
            throw new InvalidOperationException($"Ошибка компиляции {type}: {log}");
        }

        return shader;
    }
}
