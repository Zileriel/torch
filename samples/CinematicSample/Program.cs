using System.Numerics;
using Torch;
using Torch.Cinematics;
using Torch.UI;

new Engine(new GameConfig { Title = "Torch - Cinematic Lab", Width = 960, Height = 540, View = new(480, 270) })
    .Run(new CinematicGame());

sealed class CinematicGame : Game
{
    private Timeline intro = null!;
    private ShaderProgram shader = null!;
    private PostProcessStack.Entry effectEntry = null!;
    private Timeline reveal = null!;
    private float radius = 9;
    private string chapter = "Opening";
    private UiLabel status = null!;

    protected override void OnStart()
    {
        shader = ShaderProgram.FromSource(null, """
            #version 330
            in vec2 fragTexCoord;
            in vec4 fragColor;
            uniform sampler2D texture0;
            uniform vec4 colDiffuse;
            out vec4 finalColor;
            void main()
            {
                vec4 c = texture(texture0, fragTexCoord) * fragColor * colDiffuse;
                float gray = dot(c.rgb, vec3(0.299, 0.587, 0.114));
                finalColor = vec4(mix(c.rgb, vec3(gray), 0.65), c.a);
            }
            """);
        effectEntry = Scene.Renderer.PostProcessing.Add("Desaturate", new Material(shader));
        effectEntry.Enabled = false;
        Scene.Camera.Position = new(240, 135);
        Scene.Add(new World(() => radius, () => Scene.Cinematics.PlaySequence([intro, reveal]), () => effectEntry.Enabled = !effectEntry.Enabled));
        status = Scene.UI.Root.Add(new UiLabel { Position = new(8, 5), Width = 460, Height = 20, FontSize = 14 });
        status.Bind(() => $"{chapter}  |  {Scene.Cinematics.Time:F1}s", value => status.Text = value);
        Scene.UI.Root.Add(new UiLabel { Position = new(8, 248), Width = 460, Height = 18, FontSize = 14,
            Text = "Space pause  |  Enter replay  |  C skip  |  Tab effect" });

        using var stream = File.OpenRead(Path.Combine(AppContext.BaseDirectory, "intro.json"));
        var bindings = new TimelineBindings()
            .BindVector2("camera.position", p => Scene.Camera.Position = p)
            .BindFloat("camera.zoom", z => Scene.Camera.Zoom = z)
            .BindFloat("fade", a => Scene.Cinematics.Transition.Opacity = a)
            .BindFloat("beacon.radius", r => radius = r)
            .BindEvent("approach", () => chapter = "Approach")
            .BindEvent("survey", () => chapter = "Survey")
            .BindEvent("return", () => chapter = "Return");
        intro = TimelineAsset.Load(stream).Compile(bindings);
        // The reveal runs after the authored shot, carrying any remaining frame time.
        reveal = new Timeline(1).Add(new PropertyTrack<float>(
            [new(0, 1, Torch.Animation.Easing.SmoothStep), new(1, 0)],
            (a, b, t) => a + (b - a) * t, a => Scene.Cinematics.Transition.Opacity = a))
            .Add(new PropertyTrack<Vector2>([new(0, new(240, 135))], Vector2.Lerp, p => Scene.Camera.Position = p))
            .Add(new PropertyTrack<float>([new(0, 1)], (a, b, t) => a + (b - a) * t, z => Scene.Camera.Zoom = z))
            .Add(new PropertyTrack<float>([new(0, 9)], (a, b, t) => a + (b - a) * t, r => radius = r))
            .Cue(0, () => chapter = "Reveal");
        Scene.Cinematics.Completed += () => chapter = "Complete";
        Scene.Cinematics.PlaySequence([intro, reveal]);
    }

    protected override void OnStop() { Scene.Cinematics.Stop(); shader?.Dispose(); }

    private sealed class World(Func<float> radius, Action replay, Action toggleEffect) : GameObject
    {
        protected override void OnUpdate(float deltaTime)
        {
            var director = Scene!.Cinematics;
            if (Input.WasPressed(Key.Enter)) replay();
            if (Input.WasPressed(Key.Tab)) toggleEffect();
            if (Input.WasPressed(Key.C)) director.Skip();
            if (Input.WasPressed(Key.Space))
            {
                if (director.IsPlaying) director.Pause();
                else director.Resume();
            }
        }

        protected override void OnDraw()
        {
            Draw2D.Rectangle(new(-200, -200), new(1000, 700), new(25, 36, 48));
            for (var x = -200; x < 800; x += 24)
                Draw2D.Line(new(x, -200), new(x, 500), 1, new(40, 54, 68));
            for (var y = -200; y < 500; y += 24)
                Draw2D.Line(new(-200, y), new(800, y), 1, new(40, 54, 68));
            foreach (var point in new Vector2[] { new(160, 170), new(240, 135), new(410, 105) })
            {
                Draw2D.Circle(point, 30, new(42, 63, 77));
                Draw2D.Circle(point, radius(), Color.Gold);
                Draw2D.Circle(point, 4, Color.White);
            }
        }
    }
}
