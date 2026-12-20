// Quaki – eine kleine Ente wohnt auf deinem Desktop.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;

static class Program
{
    public static List<Duck> Ducks = new List<Duck>();
    public static NotifyIcon Tray;
    public static bool Cheeky = true;
    public static bool Sound = true;

    [STAThread]
    static void Main()
    {
        UI.Init();
        string[] args = Environment.GetCommandLineArgs();
        int snap = Array.IndexOf(args, "--snapshot");
        if (snap > 0) { new Duck().Snapshot(args[snap + 1], args.Length > snap + 2 ? null : "Brot? Hast du Brot?"); return; }
        Tray = new NotifyIcon { Icon = UI.AppIcon(), Text = "Quaki", Visible = !UI.Test };
        Tray.ContextMenuStrip = Menu(null);
        Tray.MouseClick += delegate(object s, MouseEventArgs e) { if (e.Button == MouseButtons.Left) foreach (Duck d in Ducks.ToArray()) d.Say(null); };
        Spawn();
        if (!UI.Test) Tray.ShowBalloonTip(4000, "Quaki ist da!", "Klick auf die Ente oder zieh sie herum. Rechtsklick auf die Ente oder hier unten: Beenden.", ToolTipIcon.Info);
        Application.Run();
        Tray.Visible = false;
    }

    public static void Spawn()
    {
        Duck d = new Duck();
        Ducks.Add(d);
        d.Show();
    }

    public static void Quit()
    {
        Tray.Visible = false;
        foreach (Duck d in Ducks.ToArray()) d.Close();
        Application.Exit();
    }

    public static ContextMenuStrip Menu(Duck d)
    {
        ContextMenuStrip m = new ContextMenuStrip { Font = UI.F(10, false), ShowImageMargin = false };
        if (d != null)
        {
            m.Items.Add("Quak sagen", null, delegate { d.Say("Quak!"); });
            m.Items.Add("Schlafen legen", null, delegate { d.Sleep(); });
            m.Items.Add("Diese Ente wegschicken", null, delegate { d.GoAway(); });
            m.Items.Add(new ToolStripSeparator());
        }
        m.Items.Add("Noch eine Ente!", null, delegate { Spawn(); });
        ToolStripMenuItem cheeky = new ToolStripMenuItem("Frech-Modus (klaut die Maus)") { Checked = Cheeky, CheckOnClick = true };
        cheeky.CheckedChanged += delegate { Cheeky = cheeky.Checked; };
        m.Items.Add(cheeky);
        ToolStripMenuItem snd = new ToolStripMenuItem("Ton an") { Checked = Sound, CheckOnClick = true };
        snd.CheckedChanged += delegate { Sound = snd.Checked; };
        m.Items.Add(snd);
        m.Items.Add(new ToolStripSeparator());
        m.Items.Add("Alle Enten beenden", null, delegate { Quit(); });
        return m;
    }
}

class Duck : LayeredForm
{
    enum Mode { Walk, Idle, Sleep, Chase, Fall, Drag, Steal, Leave }

    static readonly Random R = new Random();
    static readonly string[] Lines =
    {
        "Quak.", "Ich wohne jetzt hier.", "Hast du heute schon Wasser getrunken?",
        "Dein Desktop ist ganz schön unaufgeräumt.", "Ich bin keine Gans. Danke.",
        "Arbeitest du oder tust du nur so?", "Brot? Hast du Brot?", "Ich hab nichts gesehen. Wirklich.",
        "Mach mal Pause, Digga.", "Wer hat das Fenster aufgemacht? Ich war's nicht.",
        "Quak quak. Heißt: Du siehst heute gut aus.", "Ich bin der Chef von diesem Bildschirm.",
        "Hier unten ist es zugig.", "Ich hab Hunger. Und Langeweile.", "Psst. Hinter dir.",
        "Ich kann übrigens nicht schwimmen. Ist geheim.", "Klick mich nochmal. Trau dich.",
        "Ich bin 100 % Bio-Ente.", "Mein Lieblingsfach? Quakematik.", "Wer zuletzt quakt, quakt am besten."
    };

    readonly int W = UI.P(250), H = UI.P(190);
    float x, y, vx, vy, phase, flap;
    int dir = 1, modeTicks, talkTicks, nextTalk, quackTicks, blink;
    Mode mode = Mode.Fall;
    string bubble;
    Point dragStart, dragOffset;
    bool dragMoved;
    readonly Timer timer = new Timer { Interval = 33 };

    public Duck()
    {
        Rectangle wa = Screen.PrimaryScreen.WorkingArea;
        x = wa.Left + R.Next(Math.Max(1, wa.Width - W));
        y = wa.Top - H + UI.P(40);
        Size = new Size(W, H);
        Location = new Point((int)x, (int)y);
        nextTalk = 200 + R.Next(400);
        timer.Tick += delegate { Step(); Render(); };
        timer.Start();
        ContextMenuStrip = Program.Menu(this);
    }

    float Ground
    {
        get { return Screen.FromPoint(new Point((int)x + W / 2, (int)y + H / 2)).WorkingArea.Bottom - H; }
    }

    Rectangle Area { get { return Screen.FromPoint(new Point((int)x + W / 2, (int)y + H / 2)).WorkingArea; } }

    public void Say(string text)
    {
        if (text == null)
        {
            int h = DateTime.Now.Hour;
            if ((h >= 23 || h < 5) && R.Next(3) == 0) text = "Es ist " + DateTime.Now.ToString("HH:mm") + ". Geh pennen!";
            else text = Lines[R.Next(Lines.Length)];
        }
        bubble = text;
        talkTicks = 30 * 4 + text.Length * 2;
        quackTicks = 10;
        if (mode == Mode.Sleep) SetMode(Mode.Idle);
        if (Program.Sound) Synth.Play(Synth.Quack());
    }

    public void Sleep() { SetMode(Mode.Sleep); bubble = null; }

    public void GoAway() { SetMode(Mode.Leave); bubble = "Tschüss!"; talkTicks = 60; }

    void SetMode(Mode m) { mode = m; modeTicks = 0; }

    void Step()
    {
        modeTicks++;
        if (talkTicks > 0 && --talkTicks == 0) bubble = null;
        if (quackTicks > 0) quackTicks--;
        if (blink > 0) blink--; else if (R.Next(90) == 0) blink = 4;
        Rectangle a = Area;
        float ground = Ground, speed = UI.P(2.2f);

        switch (mode)
        {
            case Mode.Fall:
                vy += UI.S * 0.9f;
                x += vx; y += vy; flap += 0.6f;
                if (x < a.Left - W / 3 || x > a.Right - W * 2 / 3) { vx = -vx * 0.6f; x = Math.Max(a.Left - W / 3, Math.Min(a.Right - W * 2 / 3, x)); }
                if (y >= ground)
                {
                    y = ground;
                    if (vy > UI.P(10)) { vy = -vy * 0.35f; Say(R.Next(2) == 0 ? "Aua!" : "Hey! Vorsicht!"); }
                    else { vy = 0; vx = 0; SetMode(Mode.Idle); }
                }
                break;
            case Mode.Walk:
                x += dir * speed; phase += 0.35f;
                if (x < a.Left - W / 3) { x = a.Left - W / 3; dir = 1; }
                if (x > a.Right - W * 2 / 3) { x = a.Right - W * 2 / 3; dir = -1; }
                if (modeTicks > 90 && R.Next(80) == 0) SetMode(Mode.Idle);
                break;
            case Mode.Idle:
                phase = 0;
                if (modeTicks > 40 && R.Next(60) == 0) Decide();
                break;
            case Mode.Chase:
            {
                float target = Cursor.Position.X - W / 2;
                dir = target > x ? 1 : -1;
                x += dir * speed * 1.8f; phase += 0.55f;
                if (Math.Abs(target - x) < speed * 2) { SetMode(Mode.Idle); Say(R.Next(2) == 0 ? "Hab dich!" : "Was machst du da mit der Maus?"); }
                if (modeTicks > 300) SetMode(Mode.Idle);
                break;
            }
            case Mode.Steal:
                x += dir * speed * 1.5f; phase += 0.5f;
                if (x < a.Left - W / 3 || x > a.Right - W * 2 / 3) dir = -dir;
                Cursor.Position = new Point((int)x + W / 2 + dir * UI.P(42), (int)y + H - UI.P(58));
                if (modeTicks > 55) { SetMode(Mode.Idle); Say("Hier, kannst sie wiederhaben."); }
                break;
            case Mode.Sleep:
                if (modeTicks > 30 * 40) { SetMode(Mode.Idle); Say("Uaah. Gut geschlafen."); }
                break;
            case Mode.Leave:
                x += dir * speed * 2.5f; phase += 0.6f;
                if (x < a.Left - W || x > a.Right) { Close(); return; }
                break;
            case Mode.Drag:
                Point c = Cursor.Position;
                x = c.X - dragOffset.X; y = c.Y - dragOffset.Y; flap += 0.8f;
                break;
        }
        if (mode != Mode.Drag && mode != Mode.Fall && y < ground - 1) SetMode(Mode.Fall);
        if (mode != Mode.Drag && mode != Mode.Fall) y = ground;

        if (--nextTalk <= 0)
        {
            nextTalk = 30 * (20 + R.Next(40));
            if (mode != Mode.Sleep && mode != Mode.Drag) Say(null);
        }
    }

    void Decide()
    {
        int r = R.Next(100);
        if (r < 50) { dir = R.Next(2) == 0 ? -1 : 1; SetMode(Mode.Walk); }
        else if (r < 65) SetMode(Mode.Chase);
        else if (r < 72) { SetMode(Mode.Sleep); bubble = null; }
        else if (r < 77 && Program.Cheeky) { SetMode(Mode.Steal); Say("Die nehm ich mal mit!"); }
        else if (r < 85) { vy = -UI.P(12); SetMode(Mode.Fall); Say("Hopp!"); }
        else modeTicks = 0;
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left) return;
        dragStart = Cursor.Position; dragOffset = e.Location; dragMoved = false;
        SetMode(Mode.Drag);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (mode == Mode.Drag && !dragMoved)
        {
            Point c = Cursor.Position;
            if (Math.Abs(c.X - dragStart.X) + Math.Abs(c.Y - dragStart.Y) > UI.P(6)) { dragMoved = true; bubble = "Hiilfe! Lass mich runter!"; talkTicks = 9999; }
        }
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        if (mode != Mode.Drag) return;
        if (!dragMoved) { vy = -UI.P(11); vx = 0; SetMode(Mode.Fall); Say(R.Next(3) == 0 ? null : "Quak!"); }
        else { bubble = null; talkTicks = 0; vx = 0; vy = 0; SetMode(Mode.Fall); }
    }

    void Render()
    {
        if (IsDisposed) return;
        using (Bitmap b = new Bitmap(W, H, PixelFormat.Format32bppPArgb))
        {
            using (Graphics g = Graphics.FromImage(b))
            {
                UI.Hq(g);
                DrawDuck(g);
                if (bubble != null) DrawBubble(g, bubble);
                if (mode == Mode.Sleep) DrawZzz(g);
            }
            Present(b, (int)x, (int)y);
        }
    }

    // Für die README: ein Bild der Ente mit Sprechblase speichern.
    public void Snapshot(string path, string text)
    {
        timer.Stop();
        mode = text == null ? Mode.Idle : Mode.Walk; phase = 1.2f; quackTicks = text == null ? 0 : 5;
        using (Bitmap b = new Bitmap(W, H, PixelFormat.Format32bppArgb))
        {
            using (Graphics g = Graphics.FromImage(b))
            {
                UI.Hq(g);
                DrawDuck(g);
                if (text != null) DrawBubble(g, text);
            }
            b.Save(path, ImageFormat.Png);
        }
    }

    void DrawDuck(Graphics g)
    {
        float u = UI.S, cx = W / 2f, gy = H - 4 * u;
        bool walking = mode == Mode.Walk || mode == Mode.Chase || mode == Mode.Steal || mode == Mode.Leave;
        bool air = mode == Mode.Fall || mode == Mode.Drag;
        float bob = walking ? (float)Math.Abs(Math.Sin(phase)) * 3 * u : mode == Mode.Sleep ? (float)Math.Sin(modeTicks * 0.08) * 1.2f * u : 0;

        using (SolidBrush sh = new SolidBrush(Color.FromArgb(air ? 25 : 55, 0, 0, 0)))
            g.FillEllipse(sh, cx - 30 * u, gy - 5 * u, 60 * u, 9 * u);

        GraphicsState st = g.Save();
        if (dir < 0) { g.TranslateTransform(cx * 2, 0); g.ScaleTransform(-1, 1); }

        Color yellow = Color.FromArgb(255, 214, 51), dark = Color.FromArgb(240, 170, 20), orange = Color.FromArgb(255, 136, 30);
        // Füße
        float step = walking ? (float)Math.Sin(phase) * 6 * u : 0;
        using (SolidBrush fb = new SolidBrush(orange))
        {
            if (air)
            {
                g.FillEllipse(fb, cx - 12 * u, gy - 12 * u, 12 * u, 7 * u);
                g.FillEllipse(fb, cx + 2 * u, gy - 10 * u, 12 * u, 7 * u);
            }
            else
            {
                g.FillEllipse(fb, cx - 14 * u + step, gy - 6 * u, 15 * u, 6 * u);
                g.FillEllipse(fb, cx + 1 * u - step, gy - 6 * u, 15 * u, 6 * u);
            }
        }
        float by = gy - 10 * u - bob;
        RectangleF body = new RectangleF(cx - 32 * u, by - 34 * u, 60 * u, 38 * u);
        // Schwanz
        using (GraphicsPath tail = new GraphicsPath())
        {
            tail.AddPolygon(new[] { new PointF(cx - 26 * u, by - 26 * u), new PointF(cx - 40 * u, by - 36 * u), new PointF(cx - 30 * u, by - 12 * u) });
            using (SolidBrush tb = new SolidBrush(dark)) g.FillPath(tb, tail);
        }
        using (LinearGradientBrush lb = new LinearGradientBrush(body, yellow, dark, 90f)) g.FillEllipse(lb, body);
        // Flügel
        float wingLift = air ? (float)Math.Sin(flap) * 10 * u : 0;
        GraphicsState ws = g.Save();
        g.TranslateTransform(cx - 6 * u, by - 18 * u);
        g.RotateTransform(-wingLift * 2 / u);
        using (SolidBrush wb = new SolidBrush(Color.FromArgb(245, 190, 30))) g.FillEllipse(wb, -16 * u, -8 * u, 30 * u, 17 * u);
        g.Restore(ws);
        // Kopf
        float hx = cx + 16 * u, hy = by - 46 * u;
        using (SolidBrush hb = new SolidBrush(yellow)) g.FillEllipse(hb, hx - 18 * u, hy - 18 * u, 36 * u, 36 * u);
        using (SolidBrush pink = new SolidBrush(Color.FromArgb(110, 255, 120, 120))) g.FillEllipse(pink, hx - 2 * u, hy + 3 * u, 10 * u, 6 * u);
        // Schnabel
        using (SolidBrush ob = new SolidBrush(orange))
        {
            if (quackTicks > 0)
            {
                g.FillEllipse(ob, hx + 12 * u, hy - 4 * u, 22 * u, 8 * u);
                g.FillEllipse(ob, hx + 12 * u, hy + 5 * u, 19 * u, 7 * u);
                using (SolidBrush mouth = new SolidBrush(Color.FromArgb(140, 40, 20))) g.FillEllipse(mouth, hx + 14 * u, hy + 2 * u, 12 * u, 5 * u);
            }
            else g.FillEllipse(ob, hx + 12 * u, hy - 1 * u, 22 * u, 10 * u);
        }
        // Auge
        if (mode == Mode.Sleep || blink > 0)
            using (Pen p = new Pen(Color.FromArgb(40, 30, 20), 2.2f * u) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                g.DrawArc(p, hx + 1 * u, hy - 9 * u, 10 * u, 7 * u, 10, 160);
        else
        {
            g.FillEllipse(Brushes.Black, hx + 2 * u, hy - 10 * u, 9 * u, 10 * u);
            g.FillEllipse(Brushes.White, hx + 6 * u, hy - 8 * u, 3.5f * u, 3.5f * u);
        }
        g.Restore(st);
    }

    void DrawBubble(Graphics g, string text)
    {
        float u = UI.S;
        using (Font f = UI.F(10f, true))
        {
            SizeF sz = g.MeasureString(text, f, (int)(W - 24 * u));
            float bw = sz.Width + 20 * u, bh = sz.Height + 12 * u;
            float headX = W / 2f + dir * 20 * u;
            float bx = Math.Max(2 * u, Math.Min(W - bw - 2 * u, headX - bw / 2));
            float byy = Math.Max(2 * u, H - 100 * u - bh);
            RectangleF r = new RectangleF(bx, byy, bw, bh);
            using (GraphicsPath p = UI.Round(r, 12 * u))
            {
                p.AddPolygon(new[] { new PointF(headX - 7 * u, r.Bottom - 1), new PointF(headX + 7 * u, r.Bottom - 1), new PointF(headX, r.Bottom + 9 * u) });
                using (SolidBrush shadow = new SolidBrush(Color.FromArgb(50, 0, 0, 0)))
                {
                    g.TranslateTransform(0, 2 * u); g.FillPath(shadow, p); g.ResetTransform();
                }
                g.FillPath(Brushes.White, p);
            }
            using (SolidBrush tb = new SolidBrush(Color.FromArgb(30, 30, 40)))
                g.DrawString(text, f, tb, new RectangleF(r.X + 10 * u, r.Y + 6 * u, sz.Width + 2, sz.Height + 2));
        }
    }

    void DrawZzz(Graphics g)
    {
        float u = UI.S, t = modeTicks * 0.05f;
        for (int i = 0; i < 3; i++)
        {
            float k = (t + i * 0.33f) % 1f;
            using (Font f = UI.F(9 + i * 3, true))
            using (SolidBrush b = new SolidBrush(Color.FromArgb((int)(255 * (1 - k)), 120, 160, 255)))
                g.DrawString("z", f, b, W / 2f + dir * (30 + i * 12) * u, H - 80 * u - k * 50 * u);
        }
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        timer.Stop();
        Program.Ducks.Remove(this);
        if (Program.Ducks.Count == 0) Program.Quit();
        base.OnFormClosed(e);
    }
}
