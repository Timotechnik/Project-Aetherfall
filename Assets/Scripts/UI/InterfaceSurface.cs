using System;
using UnityEngine;

namespace Aetherfall.UI
{
    internal readonly struct InterfaceSurface : IDisposable
    {
        internal const string CompactHudKey = "aetherfall.compactHud";
        internal const string LargeSubtitlesKey = "aetherfall.largeSubtitles";
        internal static readonly Color Accent = new Color(.40f, .88f, .93f);
        internal static readonly Color Readable = new Color(.93f, .96f, .98f);
        private static readonly Color Surface = new Color(.035f, .075f, .10f, .96f);
        private readonly Matrix4x4 previous;
        private readonly Rect safe;
        private readonly float scale;

        internal float Width => safe.width / scale;
        internal float Height => safe.height / scale;

        internal InterfaceSurface(float minimumWidth, float minimumHeight)
        {
            previous = GUI.matrix;
            safe = Screen.safeArea;
            if (safe.width < 1f || safe.height < 1f)
                safe = new Rect(0f, 0f, Mathf.Max(Screen.width, 1), Mathf.Max(Screen.height, 1));
            scale = Mathf.Min(safe.width / minimumWidth, safe.height / minimumHeight);
            GUI.matrix = previous * Matrix4x4.TRS(new Vector3(safe.xMin, Screen.height - safe.yMax, 0f),
                Quaternion.identity, new Vector3(scale, scale, 1f));
        }

        internal Rect Centered(float width, float height) => new Rect((Width - width) / 2f, (Height - height) / 2f, width, height);

        internal Vector2 FromViewport(Vector3 position) => new Vector2(
            (position.x * Screen.width - safe.xMin) / scale, (safe.yMax - position.y * Screen.height) / scale);

        internal static void ShadeScreen() => Fill(new Rect(0f, 0f, Screen.width, Screen.height), new Color(.01f, .025f, .04f, .72f));

        internal static void Fill(Rect area, Color color)
        {
            Color previousColor = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(area, Texture2D.whiteTexture);
            GUI.color = previousColor;
        }

        internal static void Panel(Rect area, string title)
        {
            Fill(area, Surface);
            Fill(new Rect(area.x,area.yMax-1f,area.width,1f),new Color(.25f,.46f,.53f,.7f));
            Fill(new Rect(area.x,area.y,1f,area.height),new Color(.25f,.46f,.53f,.7f));
            Fill(new Rect(area.xMax-1f,area.y,1f,area.height),new Color(.25f,.46f,.53f,.7f));
            Fill(new Rect(area.x, area.y, area.width, 2f), Accent);
            var style = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, fontSize = 14 };
            style.normal.textColor = Accent;
            GUI.Label(new Rect(area.x + 12f, area.y + 5f, area.width - 24f, 21f), title, style);
        }

        internal static GUIStyle Text(int size = 14, TextAnchor alignment = TextAnchor.UpperLeft)
        {
            var style = new GUIStyle(GUI.skin.label) { fontSize = size, alignment = alignment, wordWrap = true, richText = false };
            style.normal.textColor = Readable;
            return style;
        }

        internal static bool Tab(Rect area, string label, bool active)
        {
            var style=new GUIStyle(GUI.skin.button){fontSize=15,fontStyle=active?FontStyle.Bold:FontStyle.Normal,wordWrap=true};
            style.normal.textColor=active?Accent:Readable;
            style.hover.textColor=Accent;
            style.focused.textColor=Accent;
            bool clicked=GUI.Button(area,label,style);
            if(active)Fill(new Rect(area.x+5f,area.yMax-4f,Mathf.Max(0f,area.width-10f),3f),Accent);
            return clicked;
        }

        public void Dispose() => GUI.matrix = previous;
    }
}