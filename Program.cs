using OpenTK.Windowing.Desktop;
using OpenTK.Windowing.Common;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using OpenTK.Windowing.GraphicsLibraryFramework;
using System.Drawing;
using System.Drawing.Imaging;
using System;
using System.Diagnostics;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;
using SixLabors.ImageSharp.Advanced;
using System.Data;
using System.ComponentModel.DataAnnotations;
using System.Runtime.ConstrainedExecution;
using System.Collections.Generic;
using System.IO;
using System.Data.Common;

class Material
{
    public Color color;

    public float Roughness;
    public float Transparency;
    public float Metalness;
    public float RefractionIndex;

    public bool isTransparency = false;

    public Material(float r, float g, float b,
                    float roughness = 0f,
                    float transparency = 0f,
                    float metalness = 0f,
                    float refractionIndex = 1.0f)
    {
        color= new Color(r, g, b);
        Roughness = roughness;
        Transparency = transparency;
        Metalness = metalness;
        RefractionIndex = refractionIndex;
        if (transparency > 0.0f)
        {
            isTransparency = true;
        }
    }
}
static class Materials
{
    public static readonly Material RedDiffuse = new Material(1f, 0f, 0f, roughness: 1f);
    public static readonly Material GreenDiffuse = new Material(0f, 1f, 0f, roughness: 1f);
    public static readonly Material BlueDiffuse = new Material(0f, 0f, 1f, roughness: 1f);

    public static readonly Material WhiteDiffuse = new Material(1f, 1f, 1f, roughness: 1f);
    public static readonly Material Mirror = new Material(1f, 1f, 1f, roughness: 0f, metalness: 1f);

    public static readonly Material Glass = new Material(1f, 1f, 1f, metalness: 0.5f, transparency: 1f, refractionIndex: 1.5f);
    public static readonly Material Gold = new Material(1f, 0.843f, 0f, roughness: 0.2f, metalness: 0.5f);

    public static readonly Material EmissiveRed = new Material(1f, 0f, 0f, roughness: 1f);
}


abstract class Object
{
    public Material material { get; set; }
    public abstract float? HitDistance(Ray ray);
    public abstract Vector3 HitNormal(Vector3 pos);
}

class Sphere : Object
{
    Vector3 position;

    float radius;

    

    public Sphere(Material m, float x = 0, float y = 0, float z = 0, float r = 1)
    {
        position = new Vector3(x, y, z);
        radius = r;
        material = m;
    }
    public override float? HitDistance(Ray ray)
    {
        const float epsilon = 1e-4f; // минимальное допустимое расстояние

        Vector3 L = ray.position - position;
        float R = radius;

        float a = Vector3.Dot(ray.direction, ray.direction); // = 1, если direction нормализован
        float b = 2f * Vector3.Dot(ray.direction, L);
        float c = Vector3.Dot(L, L) - R * R;

        float disc = b * b - 4f * a * c;
        if (disc < 0f)
            return null;

        float sqrtDisc = MathF.Sqrt(disc);
        float t1 = (-b - sqrtDisc) / (2f * a);
        float t2 = (-b + sqrtDisc) / (2f * a);

        // Находим ближайшее положительное пересечение
        if (t1 >= epsilon && t2 >= epsilon)
            return MathF.Min(t1, t2);
        if (t1 >= epsilon)
            return t1;
        if (t2 >= epsilon)
            return t2;

        return null; // оба пересечения за камерой или слишком близко
    }


    public override Vector3 HitNormal(Vector3 pos)
    {

        return Vector3.Normalize(pos - position);
    }

}

class Plane : Object
{
    Vector3 position;

    Vector3 normal;

    float SizeX;
    float SizeZ;

    public Plane(Material m, float x = 0, float y = 0, float z = 0,
             float rotXDegrees = 0, float rotyDegrees = 0, float rotzDegrees = 0,
             float sizex = 1, float sizez = 1)
    {
        position = new Vector3(x, y, z);

        float degToRad = MathF.PI / 180f;
        float rx = rotXDegrees * degToRad;
        float ry = rotyDegrees * degToRad;
        float rz = rotzDegrees * degToRad;

        Matrix4 rotation = Matrix4.CreateRotationX(rx) * Matrix4.CreateRotationY(ry) * Matrix4.CreateRotationZ(rz);
        this.normal = Vector3.Normalize(Vector3.TransformNormal(new Vector3(0, 1, 0), rotation)); // ← КЛЮЧЕВАЯ СТРОКА

        SizeX = sizex;
        SizeZ = sizez;
        material = m;
    }

    public override float? HitDistance(Ray ray)
    {
        const float Epsilon = 1e-3f;

        // 1. Проверка параллельности
        float denom = Vector3.Dot(normal, ray.direction);
        if (MathF.Abs(denom) < Epsilon)
            return null; // Луч почти параллелен плоскости

        // 2. Расчёт параметра пересечения t
        float t = Vector3.Dot(position - ray.position, normal) / denom;
        if (t < Epsilon)
            return null; // Пересечение позади камеры или слишком близко

        // 3. Точка пересечения
        Vector3 hitPoint = ray.position + t * ray.direction;

        // 4. Локальные оси прямоугольника на плоскости
        Vector3 planeRight = Vector3.Cross(normal, Vector3.UnitY);
        if (planeRight.LengthSquared < Epsilon)
            planeRight = Vector3.Cross(normal, Vector3.UnitX);
        planeRight = Vector3.Normalize(planeRight);
        Vector3 planeForward = Vector3.Normalize(Vector3.Cross(planeRight, normal));

        // 5. Преобразование в локальные координаты
        Vector3 local = hitPoint - position;
        float xDist = Vector3.Dot(local, planeRight);
        float zDist = Vector3.Dot(local, planeForward);

        // 6. Проверка попадания в границы
        if (MathF.Abs(xDist) > SizeX / 2f || MathF.Abs(zDist) > SizeZ / 2f)
            return null;

        return t;
    }

    public override Vector3 HitNormal(Vector3 pos)
    {
        return normal;
    }
}

    class Ray
{
    public Vector3 position { get; set; }
    public Vector3 direction { get; set; }


    public Ray(Vector3 pos, Vector3 dir)
    {
        position = pos;
        direction = Vector3.Normalize(dir);
    }
    public void InitFromDots(Vector3 pos, Vector3 second)
    {
        position = pos;
        direction = Vector3.Normalize(second-pos);
    }
    public List<Ray> ReflectRay(Vector3 pos, Vector3 normal, float roughness, int count)
    {
        List<Ray> result = new List<Ray>();
        normal = Vector3.Normalize(normal);

        // Основной (зеркальный) отражённый вектор
        Vector3 reflectionDir = Vector3.Normalize(direction - 2 * Vector3.Dot(direction, normal) * normal);

        // Смещение начальной точки вдоль нормали (bias), чтобы избежать самопересечений
        const float bias = 0.001f;
        Vector3 origin = pos + normal * bias;

        // Добавляем основной отражённый луч
        result.Add(new Ray(origin, reflectionDir));

        if (roughness <= 0.001f || count <= 0)
            return result;

        // Сэмплинг в конусе вокруг отраженного направления
        Random rand = new Random();
        float maxAngle = roughness * 0.5f * (float)Math.PI; // ширина конуса пропорциональна roughness

        // Генерация count дополнительных лучей в конусе
        for (int i = 0; i < count; i++)
        {
            // Генерация случайного направления в конусе
            Vector3 perturbedDir = SampleCone(reflectionDir, maxAngle, rand);

            result.Add(new Ray(origin, perturbedDir));
        }

        return result;
    }

    // Метод для сэмплирования единичного вектора внутри конуса вокруг direction
    private Vector3 SampleCone(Vector3 direction, float maxAngle, Random rand)
    {
        // Сэмплирование углов в сферических координатах
        float cosTheta = (float)Math.Cos(maxAngle * rand.NextDouble()); // от cos(maxAngle) до 1
        float sinTheta = (float)Math.Sqrt(1 - cosTheta * cosTheta);
        float phi = 2.0f * (float)Math.PI * (float)rand.NextDouble();

        // Базис ортонормальный к direction
        Vector3 w = Vector3.Normalize(direction);
        Vector3 u = Vector3.Normalize(Vector3.Cross(Math.Abs(w.X) > 0.1f ? Vector3.UnitY : Vector3.UnitX, w));
        Vector3 v = Vector3.Cross(w, u);

        // Комбинируем
        Vector3 sampleDir = sinTheta * (float)Math.Cos(phi) * u +
                            sinTheta * (float)Math.Sin(phi) * v +
                            cosTheta * w;

        return Vector3.Normalize(sampleDir);
    }
    public Ray? RefractRay(Vector3 pos, Vector3 normal, float refractionK)
    {
        float n = refractionK;
        float cosA = Vector3.Dot(direction, normal);
        float epsilon = 0.01f;

        bool isInside = false;

        if (cosA > 0f)
        {
            normal = -normal;
            n = 1 / n;
            isInside = true;
        }
        else
        {
            cosA = -cosA;
        }

        float disc = 1 - n * n * (1 - cosA * cosA);
        if (disc < 0)
        {
            return null; // Полное внутреннее отражение, нет преломления
        }

        Vector3 refractionDir = Vector3.Normalize(direction * n + (n * cosA - MathF.Sqrt(disc)) * normal);

        // Смещение позиции в сторону, противоположную нормали, если снаружи (входящий луч)
        // или по нормали, если внутри объекта (выходящий луч)
        Vector3 pos1 = pos + (isInside ? normal : -normal) * epsilon;

        return new Ray(pos, refractionDir);
    }

    public Ray? LightRay(Vector3 hitPos, Vector3 lightPos)
    {
        return new Ray(hitPos, Vector3.Normalize(lightPos - hitPos));
    }

    public Vector3 getSecondDotFromDist(float dist)
    {
        return position+Vector3.Normalize(direction)*dist;

    }

}
public class Color
{
    public float R;
    public float G;
    public float B;

    public Color(float r, float g, float b)
    {
        R = r;
        G=g; B=b;
    }

    public static Color operator +(Color left, Color right)
    {
        Color res = new Color(Math.Clamp( left.R+right.R, 0,1), Math.Clamp(left.G + right.G, 0, 1), Math.Clamp(left.B + right.B, 0, 1));
        return res;
    }
    public static Color operator -(Color left, Color right)
    {
        Color res = new Color(Math.Clamp(left.R - right.R, 0, 1), Math.Clamp(left.G - right.G, 0, 1), Math.Clamp(left.B - right.B, 0, 1));
        return res;
    }
    public static Color operator *(Color left, float right)
    {
        Color res = new Color(Math.Clamp(left.R * right, 0, 1), Math.Clamp(left.G * right, 0, 1), Math.Clamp(left.B * right, 0, 1));
        return res;
    }

    public static Color operator *(Color left, Color right)
    {
        Color res = new Color(Math.Clamp(left.R * right.R, 0, 1), Math.Clamp(left.G * right.G, 0, 1), Math.Clamp(left.B * right.B, 0, 1));
        return res;
    }
}
class DotLight
{
    public Vector3 Position;

    public Color color;

    public float Intensity;

    public DotLight(float x=0,float y=0,float z=0, float r=1, float g=1, float b=1, float intensity=1)
    {
        Position = new Vector3(x,y,z);
        color = new Color(r,g,b);
        Intensity = intensity;
    }
}



class Program
{
    public static Color TraceRay(Ray cur, List<Object> objArray, List<DotLight> lightArray, int depth = 3)
    {
        if (depth <= 0)
        {
            return new Color(0, 0, 0);
        }
        depth--;

        Object? nearestObj = null;
        float? minDist = null;

        foreach (Object obj in objArray)
        {
            float? curDist = obj.HitDistance(cur);

            if (curDist != null)
            {
                if (minDist == null || curDist < minDist)
                {
                    minDist = curDist;
                    nearestObj = obj;
                }
            }
        }
        if (minDist == null || nearestObj == null)
        {
            return new Color(0, 0, 0);
        }
        float NOTnullMinDist = (float)minDist;

        Color pixelColor = new Color(0, 0, 0);

        Vector3 hitPos = cur.getSecondDotFromDist(NOTnullMinDist);
        Vector3 hitNormal = nearestObj.HitNormal(hitPos);

        Material material = nearestObj.material;

        float transparency = material.Transparency;
        float metalness = material.Metalness;
        if (transparency + metalness > 1)
        {
            transparency = transparency / (transparency + metalness);
            metalness = metalness / (transparency + metalness);
        }

        List<Ray> ReflectedRays = cur.ReflectRay(hitPos, hitNormal, material.Roughness, (depth - 1) * 2);
        Ray RefractedRay = cur.RefractRay(hitPos, hitNormal, material.RefractionIndex);

        Color localColor = new Color(0, 0, 0);

        Color f004 = new Color(0.01f, 0.01f, 0.01f);
        Color f1 = new Color(1, 1, 1);
        Color f0 = material.color * material.Metalness + f004 * (1 - material.Metalness);
        Color fresnel = f0 + (f1 - f0) * (float)Math.Pow(1 - Vector3.Dot(cur.direction, hitNormal), 5);


        foreach (DotLight light in lightArray)
        {
            Ray lightRay = new Ray(new Vector3(0, 0, 0), new Vector3(1, 0, 0));
            lightRay.InitFromDots(hitPos, light.Position);

            bool isClear = true;
            float maxDist = (light.Position - hitPos).Length;
            foreach (Object obj in objArray)
            {
                float? curDist = obj.HitDistance(lightRay);

                if (curDist != null)
                {
                    if (curDist < maxDist)
                    {
                        isClear = false;
                        break;
                    }
                }
            }
            if (isClear)
            {


                float diff = Math.Max(0, Vector3.Dot(hitNormal, lightRay.direction));
                float attenuation = 1.0f / Math.Max(0.0001f, maxDist * maxDist);
                Color diffuse = material.color * light.color * light.Intensity * diff * attenuation * (f1 - fresnel);

                // --- Спекулярная компонента ---
                Vector3 viewDir = -cur.direction;
                Vector3 halfVector = Vector3.Normalize(lightRay.direction + viewDir);
                float specAngle = Math.Max(0, Vector3.Dot(hitNormal, halfVector));
                float shininess = 8 + (128 - 8) * (1 - material.Roughness);
                float specularFactor = MathF.Pow(specAngle, shininess);

                Color specular = fresnel * light.color * light.Intensity * specularFactor * attenuation;

                // --- Суммарный вклад света ---
                localColor += diffuse + specular;

            }

        }
        Color ambient = material.color * 0.15f;
        localColor += ambient;
        //добавление отражений будет позже

        Color reflectedCollor = new Color(0, 0, 0);
        float RCR = 0, RCG = 0, RCB = 0;
        foreach (Ray ray in ReflectedRays)
        {
            reflectedCollor = TraceRay(ray, objArray, lightArray, depth-1);
            RCR += reflectedCollor.R;
            RCG += reflectedCollor.G;
            RCB += reflectedCollor.B;
        }
        RCR = RCR / ReflectedRays.Count;
        RCG = RCG / ReflectedRays.Count;
        RCB = RCB / ReflectedRays.Count;
        reflectedCollor = new Color(RCR, RCG, RCB);
        reflectedCollor *= fresnel;

        Color refractedColor = new Color(0, 0, 0);

        if (RefractedRay != null)
        {
            refractedColor = TraceRay(RefractedRay, objArray, lightArray, depth);
        }
        else
        {
            refractedColor = reflectedCollor;
        }


        float brightnessMultiplier = 2f;

        pixelColor = localColor * (1 - metalness - transparency) + reflectedCollor * metalness + refractedColor * transparency;


        return pixelColor * brightnessMultiplier;
    }


    public static int shaderProgram;

    public static int CompileShader(string source, ShaderType type)
    {
        // Создаём шейдер указанного типа (VertexShader или FragmentShader)
        int shader = GL.CreateShader(type);
        GL.ShaderSource(shader, source); // Загружаем исходный код шейдера
        GL.CompileShader(shader); // Компилируем шейдер

        // Проверяем статус компиляции
        GL.GetShader(shader, ShaderParameter.CompileStatus, out int status);
        if (status == 0) // Если произошла ошибка
        {
            string log = GL.GetShaderInfoLog(shader); // Получаем лог ошибки
            Console.WriteLine($"Ошибка компиляции {type}: {log}");
            throw new Exception("Не удалось скомпилировать шейдер."); // Генерируем исключение
        }

        return shader; // Возвращаем идентификатор шейдера
    }

    public static int CompileSaders1()
    {
        string vertexShaderSource =
            @"#version 330 core

            layout(location = 0) in vec3 aPosition;
            layout(location = 1) in vec3 aColor;
            layout(location = 2) in vec2 aTexCoord;

            out vec3 FragColor;
            out vec2 TexCoord;
            out float alphaChannel;

            uniform mat4 model;
            uniform mat4 view;
            uniform mat4 projection;
            uniform float aChannel;

            void main()
            {
                gl_Position = projection * view * model * vec4(aPosition, 1.0);
                FragColor = aColor;
                TexCoord = aTexCoord;
                alphaChannel = aChannel;
            }
            ";

        string fragmentShaderSource =
            @"#version 330 core

            in vec3 FragColor;
            in vec2 TexCoord;
            in float alphaChannel;

            out vec4 FragColorOut;

            uniform sampler2D texture1;

            void main()
            {
                FragColorOut = texture(texture1, TexCoord);
            }
            ";
        // Компиляция шейдеров
        int vertexShader = CompileShader(vertexShaderSource, ShaderType.VertexShader);
        int fragmentShader = CompileShader(fragmentShaderSource, ShaderType.FragmentShader);

        // Создание и связывание шейдерной программы
        int shader = GL.CreateProgram();
        GL.AttachShader(shader, vertexShader);
        GL.AttachShader(shader, fragmentShader);
        GL.LinkProgram(shader);

        Console.WriteLine($"Shader: {shader}");

        // Проверка на ошибки линковки
        GL.GetProgram(shader, GetProgramParameterName.LinkStatus, out int linkStatus);
        if (linkStatus == 0)
        {
            string log = GL.GetProgramInfoLog(shader);
            Console.WriteLine($"Ошибка линковки программы: {log}");
            throw new Exception("Не удалось связать шейдерную программу.");
        }

        // Удаляем шейдеры после линковки
        GL.DeleteShader(vertexShader);
        GL.DeleteShader(fragmentShader);

        // Сохраняем ID программы для использования в рендеринге
        shaderProgram = shader;
        return shaderProgram;

    }
    public static void Main()
    {
        int width = 1000;
        int height = 1000;
        float fovX = 55.0f;
        float fovY = 55.0f;

        using var image = new Image<Rgb24>(width, height);

        Vector3 cameraPos = new Vector3(3.5f, 3.5f, 0 - 3.5f);
        //Vector3 cameraPos = new Vector3(-2.5f, -1.25f, 2.5f);
        Vector3 lookAt = new Vector3(-0.5f, -0.5f, 0); // куда смотрит
        //Vector3 lookAt = new Vector3(0.0f, 0.0f, 0.0f); // куда смотрит
        Vector3 up = new Vector3(0, 1, 0);     // мировой вверх

        // Базис камеры
        Vector3 forward = Vector3.Normalize(lookAt - cameraPos);
        Vector3 right = Vector3.Normalize(Vector3.Cross(forward, up));
        Vector3 camUp = Vector3.Cross(right, forward);

        List<Object> objects = new List<Object>();
        List<DotLight> dotLights = new List<DotLight>();

        objects.Add(new Sphere(new Material(1, 1, 1, roughness: 0.0f, metalness: 0.7f), z: 3));
        objects.Add(new Sphere(new Material(1, 0, 0, roughness: 0.0f, metalness: 0.5f), x: 0, y: 2, z: 3, r: 0.5f));
        objects.Add(new Sphere(Materials.Gold, x: 0, y: 0, z: 0, r: 0.5f));
        objects.Add(new Sphere(Materials.Glass, x: 0, y: 0, z: -2, r: 0.9f));
        objects.Add(new Plane(new Material(0.3f, 0.3f, 0.3f, 1, 0, 0, 1), x: 0, y: -4, z: 0, sizex: 20, sizez: 20));
        objects.Add(new Plane(Materials.WhiteDiffuse, x: 0, y: 4, z: 0, rotXDegrees: 180, sizex: 8, sizez: 8));
        objects.Add(new Plane(Materials.WhiteDiffuse, x: 0, y: 0, z: 4, rotXDegrees: 270, sizex: 8, sizez: 8));
        objects.Add(new Plane(Materials.WhiteDiffuse, x: 4, y: 0, z: 0, rotzDegrees: 90, sizex: 8, sizez: 8));
        objects.Add(new Plane(Materials.WhiteDiffuse, x: -4, y: 0, z: 0, rotzDegrees: 270, sizex: 8, sizez: 8));
        objects.Add(new Plane(Materials.WhiteDiffuse, x: 0, y: 0, z: -4, rotXDegrees: 90, sizex: 8, sizez: 8));

        dotLights.Add(new DotLight(y: 3, r: 1, g: 1, b: 1, intensity: 1));
        dotLights.Add(new DotLight(y: 0, x: 2, z: 3, g: 1, intensity: 1));
        dotLights.Add(new DotLight(y: 3, x: 0, z: 0, g: 1, intensity: 1));
        dotLights.Add(new DotLight(y: -3, x: 0, z: 3, r:1, g: 0, b:0, intensity: 1));
        dotLights.Add(new DotLight(y: -3, x: 0, z: 0, r: 0, g: 1, b: 0, intensity: 1));
        dotLights.Add(new DotLight(y: -3, x: 0, z: -3, r: 0, g: 0, b: 1, intensity: 1));

        dotLights.Add(new DotLight(y: -1, x: -3.0f, z: 2.2f, r: 1, g: 0, b: 0, intensity: 1));
        dotLights.Add(new DotLight(y: -1, x: -3.0f, z: 1.7f, r: 0, g: 1, b: 0, intensity: 1));
        dotLights.Add(new DotLight(y: -1, x: -3.0f, z: 1.2f, r: 0, g: 0, b: 1, intensity: 1));

        float tanHalfFovX = (float)Math.Tan(fovX * 0.5 * Math.PI / 180.0);
        float tanHalfFovY = (float)Math.Tan(fovY * 0.5 * Math.PI / 180.0);

        Stopwatch stopwatch = new Stopwatch();
        stopwatch.Start();

        Parallel.For(0, height, y =>
        //for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                float px = (2f * (x + 0.5f) / width - 1f) * tanHalfFovX;
                float py = (1f - 2f * (y + 0.5f) / height) * tanHalfFovY;

                Vector3 rayDir = Vector3.Normalize(
            right * px +
            camUp * py +
            forward
        );
                Ray ray = new Ray(cameraPos, rayDir);

                Color c = TraceRay(ray, objects, dotLights, 4); // MyColor с R, G, B в [0,1]

                byte r = (byte)(Math.Clamp(c.R, 0, 1) * 255);
                byte g = (byte)(Math.Clamp(c.G, 0, 1) * 255);
                byte b = (byte)(Math.Clamp(c.B, 0, 1) * 255);

                image[x, y] = new Rgb24(r, g, b);
            }
        }
        );

        Console.WriteLine("Время выполнения: {0} мс", stopwatch.ElapsedMilliseconds);
        Console.WriteLine("Полное время: {0}", stopwatch.Elapsed);


        image.SaveAsJpeg("render.jpg");

        var nativeSettings = new NativeWindowSettings()
        {
            Size = new Vector2i(1000, 1000),
            Title = "OpenGL Image Display",
        };

        using var window = new Game(nativeSettings);
        window.Run();
    }
}
class Game : GameWindow
{
    private int texture;
    private int quadVAO, quadVBO;

    public Game(NativeWindowSettings settings)
        : base(GameWindowSettings.Default, settings) { }

    protected override void OnLoad()
    {
        base.OnLoad();

        // Загружаем изображение
        using var image = SixLabors.ImageSharp.Image.Load<SixLabors.ImageSharp.PixelFormats.Rgb24>("render.jpg");

        texture = LoadTextureFromImage(image);

        // Простой fullscreen-квад
        float[] quadVertices = {
            // positions   // texCoords
            -1f,  1f,      0f, -1f,//верхняя
            -1f, -1f,      0f, 0f,//верхняя
             1f, -1f,      1f, 0f,//нижняя

            -1f,  1f,      0f, -1f,//верхняя
             1f, -1f,      1f, 0f,//нижняя
             1f,  1f,      1f, -1f,//нижняя
        };

        quadVAO = GL.GenVertexArray();
        quadVBO = GL.GenBuffer();
        GL.BindVertexArray(quadVAO);

        GL.BindBuffer(BufferTarget.ArrayBuffer, quadVBO);
        GL.BufferData(BufferTarget.ArrayBuffer, quadVertices.Length * sizeof(float), quadVertices, BufferUsageHint.StaticDraw);

        GL.EnableVertexAttribArray(0);
        GL.VertexAttribPointer(0, 2, VertexAttribPointerType.Float, false, 4 * sizeof(float), 0);

        GL.EnableVertexAttribArray(1);
        GL.VertexAttribPointer(1, 2, VertexAttribPointerType.Float, false, 4 * sizeof(float), 2 * sizeof(float));

        // Простой shader
        shader = ShaderHelper.CreateSimpleShader();
        GL.UseProgram(shader);
    }

    protected override void OnRenderFrame(FrameEventArgs args)
    {
        base.OnRenderFrame(args);

        GL.Clear(ClearBufferMask.ColorBufferBit);

        GL.UseProgram(shader);
        GL.BindVertexArray(quadVAO);
        GL.BindTexture(TextureTarget.Texture2D, texture);
        GL.DrawArrays(PrimitiveType.Triangles, 0, 20);

        SwapBuffers();
    }

    private int shader;

    private int LoadTextureFromImage(Image<Rgb24> image)
    {
        int tex;
        tex = GL.GenTexture();
        GL.BindTexture(TextureTarget.Texture2D, tex);

        // ImageSharp хранит данные в row-major order
        var pixels = new byte[image.Width * image.Height * 3];
        image.CopyPixelDataTo(pixels);

        GL.TexImage2D(TextureTarget.Texture2D,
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

        return tex;
    }
}

static class ShaderHelper
{
    public static int CreateSimpleShader()
    {
        string vertexShaderSource = @"
        #version 330 core
        layout(location = 0) in vec2 aPos;
        layout(location = 1) in vec2 aTex;
        out vec2 TexCoord;
        void main()
        {
            gl_Position = vec4(aPos, 0.0, 1.0);
            TexCoord = aTex;
        }";

        string fragmentShaderSource = @"
        #version 330 core
        out vec4 FragColor;
        in vec2 TexCoord;
        uniform sampler2D screenTexture;
        void main()
        {
            FragColor = texture(screenTexture, TexCoord);
        }";

        int vertex = GL.CreateShader(ShaderType.VertexShader);
        GL.ShaderSource(vertex, vertexShaderSource);
        GL.CompileShader(vertex);

        int fragment = GL.CreateShader(ShaderType.FragmentShader);
        GL.ShaderSource(fragment, fragmentShaderSource);
        GL.CompileShader(fragment);

        int program = GL.CreateProgram();
        GL.AttachShader(program, vertex);
        GL.AttachShader(program, fragment);
        GL.LinkProgram(program);

        GL.DeleteShader(vertex);
        GL.DeleteShader(fragment);

        return program;
    }
}

