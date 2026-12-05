using System;
using System.Collections.Generic;
using System.Windows.Media;

namespace KeyOverlay
{
    /// <summary>
    /// 一条“键雨”残影：横向圆角短条，从按键顶部出发，匀速向上飘固定距离后消失。
    /// </summary>
    public class Drop
    {
        public double X;
        public double Y;
        public double W;
        public double H;
        public double StartY;
        public double Dist;
        public double Age;
        public double Life;
        public Color Color;
    }

    public class RainSystem
    {
        private List<Drop> drops = new List<Drop>();
        private RainSettings settings;

        public RainSystem(RainSettings s)
        {
            settings = s;
        }

        public List<Drop> Drops
        {
            get { return drops; }
        }

        public void SetSettings(RainSettings s)
        {
            settings = s;
        }

        public void Spawn(double x, double startY, double w, double h, double dist, Color color)
        {
            if (settings == null || !settings.Enabled) return;
            if (drops.Count >= settings.Max)
            {
                if (drops.Count == 0) return;
                drops.RemoveAt(0);
            }
            Drop d = new Drop();
            d.X = x;
            d.StartY = startY;
            d.Y = startY;
            d.W = w;
            d.H = h;
            d.Dist = dist;
            d.Life = settings.Life > 0.05 ? settings.Life : 1.0;
            d.Color = color;
            drops.Add(d);
        }

        public void Update(double dt)
        {
            if (dt <= 0) return;
            for (int i = drops.Count - 1; i >= 0; i--)
            {
                Drop d = drops[i];
                d.Age += dt;
                if (d.Age >= d.Life)
                {
                    drops.RemoveAt(i);
                    continue;
                }
                d.Y = d.StartY - d.Dist * (d.Age / d.Life);
            }
        }

        public void Clear()
        {
            drops.Clear();
        }
    }
}
