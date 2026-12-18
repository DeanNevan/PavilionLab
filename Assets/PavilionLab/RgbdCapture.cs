using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PavilionLab
{
    [Serializable]
    public struct Detection
    {
        public int instanceId;
        public SemanticClass category;
        public string label;
        public int x, y, width, height, visiblePixels;
    }

    public sealed class RgbdFrame
    {
        public const int Width = 320;
        public const int Height = 180;
        public const float NearMetres = 0.03f;
        public const float FarMetres = 15f;
        public const float RgbFarMetres = 120f;
        public int sequence;
        public double seconds;
        public Vector3 cameraPosition, robotPosition;
        public Quaternion cameraRotation, robotRotation;
        public float fx, fy, cx, cy;
        public byte[] rgb, classes;
        public ushort[] depthMm, instances;
        public Detection[] detections;

        public bool TryUnproject(int x, int y, out Vector3 position)
        {
            position = default;
            if ((uint)x >= Width || (uint)y >= Height) return false;
            float depth = depthMm[y * Width + x] * 0.001f;
            if (depth <= 0) return false;
            position = cameraPosition + cameraRotation * new Vector3((x + 0.5f - cx) * depth / fx,
                (y + 0.5f - cy) * depth / fy, depth);
            return true;
        }
    }

    internal sealed class RgbdCapture : IDisposable
    {
        private readonly Camera camera;
        private readonly Shader shader;
        private readonly RenderTexture rgbTarget, sampleTarget;
        private readonly Texture2D samples;
        private readonly Color32[] depthPreview = new Color32[RgbdFrame.Width * RgbdFrame.Height];
        private readonly Color32[] classPreview = new Color32[RgbdFrame.Width * RgbdFrame.Height];
        private readonly SemanticIndex labels;
        private readonly Box[] boxes;
        internal Texture2D Rgb { get; }
        internal Texture2D Depth { get; }
        internal Texture2D Classes { get; }

        private struct Box
        {
            public int minX, minY, maxX, maxY, pixels;

            public void Include(int x, int y)
            {
                if (pixels++ == 0) { minX = maxX = x; minY = maxY = y; return; }
                minX = Mathf.Min(minX, x);
                minY = Mathf.Min(minY, y);
                maxX = Mathf.Max(maxX, x);
                maxY = Mathf.Max(maxY, y);
            }
        }

        internal RgbdCapture(Camera camera, SemanticIndex labels, Shader shader)
        {
            this.camera = camera;
            this.labels = labels;
            this.shader = shader;
            if (!shader || !shader.isSupported || !SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGBFloat))
                throw new InvalidOperationException("Pavilion Lab needs a graphics device with ARGBFloat support and the Built-in Render Pipeline.");
            boxes = new Box[labels.Count];
            rgbTarget = new RenderTexture(RgbdFrame.Width, RgbdFrame.Height, 24, RenderTextureFormat.ARGB32);
            sampleTarget = new RenderTexture(RgbdFrame.Width, RgbdFrame.Height, 24, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
            samples = new Texture2D(RgbdFrame.Width, RgbdFrame.Height, TextureFormat.RGBAFloat, false, true);
            Rgb = new Texture2D(RgbdFrame.Width, RgbdFrame.Height, TextureFormat.RGB24, false);
            Depth = new Texture2D(RgbdFrame.Width, RgbdFrame.Height, TextureFormat.RGBA32, false);
            Classes = new Texture2D(RgbdFrame.Width, RgbdFrame.Height, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            camera.aspect = (float)RgbdFrame.Width / RgbdFrame.Height;
            camera.rect = new Rect(0, 0, 1, 1);
            camera.nearClipPlane = RgbdFrame.NearMetres;
            camera.farClipPlane = RgbdFrame.RgbFarMetres;
            camera.allowHDR = false;
            camera.allowMSAA = false;
            camera.renderingPath = RenderingPath.Forward;
            camera.ResetProjectionMatrix();
        }

        internal RgbdFrame Capture(int sequence, Transform robot, Vector3 robotPosition)
        {
            float focal = RgbdFrame.Height * 0.5f / Mathf.Tan(camera.fieldOfView * 0.5f * Mathf.Deg2Rad);
            var frame = new RgbdFrame
            {
                sequence = sequence, seconds = Time.timeAsDouble,
                cameraPosition = camera.transform.position, cameraRotation = camera.transform.rotation,
                robotPosition = robotPosition, robotRotation = robot.rotation,
                fx = focal, fy = focal, cx = RgbdFrame.Width * 0.5f, cy = RgbdFrame.Height * 0.5f
            };
            var oldActive = RenderTexture.active;
            var oldTarget = camera.targetTexture;
            var oldClear = camera.clearFlags;
            var oldBackground = camera.backgroundColor;
            float oldFar = camera.farClipPlane;
            try
            {
                camera.targetTexture = rgbTarget;
                camera.farClipPlane = RgbdFrame.RgbFarMetres;
                camera.Render();
                Read(Rgb, rgbTarget);
                Rgb.Apply(false);
                frame.rgb = Rgb.GetRawTextureData<byte>().ToArray();

                camera.targetTexture = sampleTarget;
                camera.farClipPlane = RgbdFrame.FarMetres;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = Color.clear;
                camera.RenderWithShader(shader, "RenderType");
                Read(samples, sampleTarget);
                Decode(frame);
                return frame;
            }
            finally
            {
                camera.targetTexture = oldTarget;
                camera.clearFlags = oldClear;
                camera.backgroundColor = oldBackground;
                camera.farClipPlane = oldFar;
                RenderTexture.active = oldActive;
            }
        }

        private void Decode(RgbdFrame frame)
        {
            int size = RgbdFrame.Width * RgbdFrame.Height;
            frame.depthMm = new ushort[size];
            frame.classes = new byte[size];
            frame.instances = new ushort[size];
            Array.Clear(boxes, 0, boxes.Length);
            var values = samples.GetPixelData<Color>(0);
            for (int index = 0; index < size; index++)
            {
                Color value = values[index];
                bool valid = value.r >= RgbdFrame.NearMetres && value.r <= RgbdFrame.FarMetres;
                int category = valid ? Mathf.Clamp(Mathf.RoundToInt(value.g), 0, SemanticIndex.Palette.Length - 1) : 0;
                int id = valid ? Mathf.Clamp(Mathf.RoundToInt(value.b), 0, labels.Count - 1) : 0;
                frame.depthMm[index] = valid ? (ushort)Mathf.RoundToInt(value.r * 1000f) : (ushort)0;
                frame.classes[index] = (byte)category;
                frame.instances[index] = (ushort)id;
                if (id != 0) boxes[id].Include(index % RgbdFrame.Width, index / RgbdFrame.Width);
                float tone = Mathf.Sqrt(Mathf.Clamp01(value.r / RgbdFrame.FarMetres));
                depthPreview[index] = valid ? (Color32)Color.Lerp(new Color(0.79f, 0.96f, 0.98f), new Color(0.13f, 0.23f, 0.49f), tone) : SemanticIndex.Palette[0];
                classPreview[index] = SemanticIndex.Palette[category];
            }
            var detections = new List<Detection>();
            for (int id = 1; id < boxes.Length; id++)
            {
                var box = boxes[id];
                if (box.pixels < 12) continue;
                var label = labels[id];
                detections.Add(new Detection
                {
                    instanceId = id, category = label.Category, label = label.Name, visiblePixels = box.pixels,
                    x = box.minX, y = box.minY, width = box.maxX - box.minX + 1, height = box.maxY - box.minY + 1
                });
            }
            detections.Sort((first, second) =>
            {
                int bySize = second.visiblePixels.CompareTo(first.visiblePixels);
                return bySize != 0 ? bySize : first.instanceId.CompareTo(second.instanceId);
            });
            frame.detections = detections.ToArray();
            Depth.SetPixels32(depthPreview);
            Classes.SetPixels32(classPreview);
            Depth.Apply(false);
            Classes.Apply(false);
        }

        private static void Read(Texture2D image, RenderTexture target)
        {
            RenderTexture.active = target;
            image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0, false);
        }

        public void Dispose()
        {
            rgbTarget.Release();
            sampleTarget.Release();
            Object.Destroy(rgbTarget);
            Object.Destroy(sampleTarget);
            Object.Destroy(samples);
            Object.Destroy(Rgb);
            Object.Destroy(Depth);
            Object.Destroy(Classes);
        }
    }
}
