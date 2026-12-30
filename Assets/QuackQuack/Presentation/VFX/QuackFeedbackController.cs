using System;
using UnityEngine;
using QuackQuack.Presentation.Weapons;

namespace QuackQuack.Presentation.VFX
{
    [RequireComponent(typeof(LineRenderer), typeof(AudioSource))]
    public sealed class QuackFeedbackController : MonoBehaviour
    {
        public Action Finished;
        private LineRenderer ring;
        private AudioSource audioSource;
        private float age, radius, duration;
        private Color tint;
        private SpriteRenderer follow;
        private bool outline;
        private bool frontal;
        private readonly LineRenderer[] innerArcs = new LineRenderer[2];
        private readonly LineRenderer[] arcBorders = new LineRenderer[3];
        private static readonly AnimationCurve FlatWidth=AnimationCurve.Constant(0,1,1);
        private readonly Vector3[] arcPoints = new Vector3[21];
        public bool IsFrontal => frontal && IsPlaying;
        public float Radius => radius;
        public float ConeAngle { get; private set; }
        public Vector2 Facing { get; private set; }
        private static readonly Vector3[] circle = CreateCircle();
        public bool ExternallyDriven { get; set; }
        public bool IsPlaying { get; private set; }
        public bool IsOutline => outline && IsPlaying;
        public float Age => age;
        public void Initialize(Material material)
        {
            ring = GetComponent<LineRenderer>();
            audioSource = GetComponent<AudioSource>();
            audioSource.playOnAwake = false; audioSource.loop = false; audioSource.spatialBlend = 0;
            ring.sharedMaterial = material;
            ring.useWorldSpace = false;
            ring.loop = true;
            ring.positionCount = 0;
            ring.sortingOrder = 15;
            ring.enabled = false;
            for (int i = 0; i < innerArcs.Length; i++)
            {
                if (innerArcs[i] == null)
                {
                    innerArcs[i] = new GameObject("Quack inner arc " + i).AddComponent<LineRenderer>();
                    innerArcs[i].transform.SetParent(transform, false);
                }
                var line = innerArcs[i]; line.sharedMaterial = material; line.useWorldSpace = false;
                line.loop = false; line.sortingOrder = 15; line.enabled = false;
            }
            for(int i=0;i<arcBorders.Length;i++)
            {
                if(arcBorders[i]==null)
                {arcBorders[i]=new GameObject("Quack arc border "+i).AddComponent<LineRenderer>();arcBorders[i].transform.SetParent(transform,false);}
                var line=arcBorders[i];line.sharedMaterial=material;line.useWorldSpace=false;
                line.loop=false;line.sortingOrder=14;line.enabled=false;
            }
        }
        public void Play(Vector2 position, float size, Color color, float seconds)
        {
            if (float.IsNaN(size) || float.IsInfinity(size) || size < 0 ||
                float.IsNaN(seconds) || float.IsInfinity(seconds) || seconds <= 0)
                throw new ArgumentOutOfRangeException(nameof(seconds));
            transform.position = position;
            radius = size; tint = color; duration = seconds; age = 0;
            follow = null; outline = false; IsPlaying = true;
            frontal = false; ConeAngle = 0; Facing = Vector2.zero; ring.loop = true;
            ring.widthCurve=FlatWidth;ring.numCapVertices=0;
            foreach (var line in innerArcs) line.enabled = false;
            foreach (var line in arcBorders) line.enabled = false;
            ring.positionCount = circle.Length; ring.enabled = true;
            Draw();
        }

        public void PlayFrontal(Vector2 position, Vector2 direction, float size, float angle, Color color, float seconds)
        {
            if (float.IsNaN(angle) || float.IsInfinity(angle) || angle <= 0 || angle > 360 ||
                float.IsNaN(direction.x) || float.IsNaN(direction.y) || float.IsInfinity(direction.x) ||
                float.IsInfinity(direction.y) || direction.sqrMagnitude <= 0)
                throw new ArgumentOutOfRangeException(nameof(angle));
            Play(position, size, color, seconds);
            frontal = true; ConeAngle = angle; Facing = direction.normalized;
            ring.loop = false;
            for (int i = 0; i < 3; i++)
            {
                var line = i == 2 ? ring : innerArcs[i];
                WeaponVisuals.WriteFrontalArc(arcPoints, Vector2.zero, Facing, size * (.4f + .3f * i), angle);
                line.positionCount = arcPoints.Length; line.SetPositions(arcPoints); line.enabled = true;
                WeaponVisuals.StyleFrontalLine(line);
                var border=arcBorders[i];WeaponVisuals.StyleFrontalLine(border);
                border.positionCount=arcPoints.Length;border.SetPositions(arcPoints);border.enabled=true;
            }
            Draw();
        }

        public void PlayOutline(SpriteRenderer target, float seconds)
        {
            Play(target.bounds.center, Mathf.Max(target.bounds.extents.x, target.bounds.extents.y) + 0.08f, Color.white, seconds);
            follow = target; outline = true; Draw();
        }

        public void PlaySound(AudioClip clip, float volume)
        {
            if (clip == null) return;
            audioSource.clip = clip; audioSource.volume = Mathf.Clamp01(volume); audioSource.Play();
        }

        public void PauseAudio(bool paused) { if (paused) audioSource.Pause(); else if (IsPlaying) audioSource.UnPause(); }

        public void ResetEffect()
        {
            age = radius = duration = 0; IsPlaying = false; follow = null; outline = false; Finished = null;
            frontal = false; ConeAngle = 0; Facing = Vector2.zero;
            foreach(var line in innerArcs) if(line != null) { line.enabled = false; line.positionCount = 0; }
            foreach(var line in arcBorders) if(line != null) { line.enabled = false; line.positionCount = 0; }
            if (ring != null) { ring.enabled = false; ring.positionCount = 0; ring.startColor = ring.endColor = Color.clear; }
            if (audioSource != null) { audioSource.Stop(); audioSource.clip = null; }
        }

        private void Update() { if (!ExternallyDriven) Advance(Time.deltaTime); }

        public void Advance(float seconds)
        {
            if (float.IsNaN(seconds) || float.IsInfinity(seconds) || seconds < 0) throw new ArgumentOutOfRangeException(nameof(seconds));
            if (!IsPlaying) return;
            if (outline && (follow == null || !follow.gameObject.activeInHierarchy)) follow = null;
            age += seconds;
            if (age >= duration) { Finish(); return; }
            Draw();
        }

        private void Draw()
        {
            float t = Mathf.Clamp01(age / duration);
            if (frontal)
            {
                var frontalTint=Color.Lerp(tint,Color.white,.25f);frontalTint.a=1-t;
                for(int i=0;i<3;i++)
                {
                    var line=i==2?ring:innerArcs[i];
                    float width=(.10f+.055f*i)*(1-.3f*t);
                    line.widthMultiplier=width;line.startColor=line.endColor=frontalTint;
                    var border=arcBorders[i];border.widthMultiplier=width+.055f*(1-.3f*t);
                    border.startColor=border.endColor=new Color(.12f,.08f,.03f,.85f*(1-t));
                }
                return; // Tapered ribbons fade without moving the accepted damage boundary.
            }
            if (outline && follow != null) transform.position = follow.bounds.center;
            ring.startWidth = ring.endWidth = outline ? 0.07f : Mathf.Lerp(0.14f, 0.025f, t);
            var color = tint; color.a = 1 - t;
            ring.startColor = ring.endColor = color;
            float size = radius * (outline ? 1 : Mathf.Lerp(0.15f, 1, t));
            for (int i = 0; i < circle.Length; i++) ring.SetPosition(i, circle[i] * size);
        }

        private void Finish()
        {
            IsPlaying = false; ring.enabled = false; audioSource.Stop();
            foreach(var line in innerArcs) line.enabled = false;
            foreach(var line in arcBorders) line.enabled = false;
            Finished?.Invoke();
        }

        private static Vector3[] CreateCircle()
        {
            var points = new Vector3[48];
            for (int i = 0; i < points.Length; i++)
            {
                float angle = i * Mathf.PI * 2 / points.Length;
                points[i] = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0);
            }
            return points;
        }
    }
}
