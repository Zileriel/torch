using System.Numerics;
using Torch;
using Torch.UI;

new Engine(new GameConfig
{
    Title = "Torch - Rendering Lab", Width = 960, Height = 540,
    View = new(320, 180)
}).Run(new RenderingGame());

sealed class RenderingGame : Game
{
    private ShaderProgram shader = null!;
    private Material effect = null!;
    private ParticleEmitter particles = null!;
    private Light2D playerLight = null!;
    private UiLabel status = null!;

    protected override void OnStart()
    {
        Scene.Add(new Floor { DrawOrder = -100 });
        foreach (var position in new[] { new Vector2(-60, -26), new Vector2(30, 20), new Vector2(80, -45) })
        {
            Scene.Add(new Pillar { Transform = { Position = position } });
            Scene.Add(new ShadowCaster([new(-8, -8), new(8, -8), new(8, 8), new(-8, 8)])
                { Transform = { Position = position } });
        }
        playerLight = Scene.Add(new Light2D { Radius = 82, Color = new(125, 195, 255), Intensity = 1 });
        Scene.Add(new Walker(playerLight));
        Scene.Add(new Light2D { Radius = 85, Color = new(255, 155, 75), Intensity = 0.9f,
            Transform = { Position = new(-55, -25) } });
        particles = Scene.Add(new ParticleEmitter(new()
        {
            Rate = 0, Lifetime = 0.75f, Speed = 55, SpreadDegrees = 360,
            StartSize = 3, EndSize = 0, StartColor = Color.Gold, EndColor = new(255, 75, 35, 0)
        }) { Emitting = false, DrawOrder = 10 });
        Scene.Renderer.Lighting.Enabled = true;
        Scene.Camera.ClearColor = new(20, 24, 36);
        Scene.AddCamera(new Camera { Viewport = new(226, 8, 86, 54), Zoom = 0.35f, Order = 1,
            ClearColor = new(20, 24, 36) });
        shader = ShaderProgram.FromSource(null, """
            #version 330
            in vec2 fragTexCoord;
            in vec4 fragColor;
            uniform sampler2D texture0;
            uniform vec4 colDiffuse;
            uniform float strength;
            out vec4 finalColor;
            void main()
            {
                vec4 color = texture(texture0, fragTexCoord) * fragColor * colDiffuse;
                float line = mod(gl_FragCoord.y, 2.0) < 1.0 ? 1.0 - strength : 1.0;
                finalColor = vec4(color.rgb * line, color.a);
            }
            """);
        effect = new(shader);
        effect.Set("strength", 0.12f);
        Scene.Renderer.PostEffects.Add(effect);
        status = Scene.UI.Root.Add(new UiLabel { Position = new(6, 4), Width = 215, Height = 14, FontSize = 10,
            Tint = Color.White });
        Scene.UI.Root.Add(new UiLabel { Position = new(6, 150), Width = 310, Height = 14, FontSize = 10,
            Text = "WASD move  |  Click burst  |  Enter stats", Tint = Color.White });
        Scene.UI.Root.Add(new UiLabel { Position = new(6, 164), Width = 310, Height = 14, FontSize = 10,
            Text = "Tab shader  |  Space lights", Tint = Color.White });
        UpdateStatus();
        Scene.Add(new Controls(() =>
        {
            if (Input.WasPressed(Key.Enter))
                Scene.Renderer.ShowDiagnostics = !Scene.Renderer.ShowDiagnostics;
            if (Input.WasPressed(Key.Tab))
            {
                if (Scene.Renderer.PostEffects.Count == 0)
                    Scene.Renderer.PostEffects.Add(effect);
                else
                    Scene.Renderer.PostEffects.Clear();
                UpdateStatus();
            }
            if (Input.WasPressed(Key.Space))
            {
                Scene.Renderer.Lighting.Enabled = !Scene.Renderer.Lighting.Enabled;
                UpdateStatus();
            }
            if (Input.IsMouseInView && Input.WasMousePressed(MouseButton.Left))
            {
                particles.Transform.Position = Scene.ScreenToWorld(Input.MousePosition);
                particles.Emit(70);
            }
        }));
    }

    private void UpdateStatus() => status.Text = $"Lights {(Scene.Renderer.Lighting.Enabled ? "on" : "off")}  Shader {(Scene.Renderer.PostEffects.Count > 0 ? "on" : "off")}";
    protected override void OnStop() => shader?.Dispose();

    private sealed class Floor : GameObject
    {
        protected override void OnDraw()
        {
            Draw2D.Rectangle(new(-160, -100), new(320, 200), new(62, 85, 94));
            for (var x = -160; x <= 160; x += 16)
                Draw2D.Line(new(x, -100), new(x, 100), 1, new(75, 101, 110));
            for (var y = -100; y <= 100; y += 16)
                Draw2D.Line(new(-160, y), new(160, y), 1, new(75, 101, 110));
        }
    }

    private sealed class Pillar : GameObject
    {
        protected override void OnDraw() => Draw2D.Rectangle(Transform.Position - new Vector2(8), new(16), new(140, 124, 99));
    }

    private sealed class Walker(Light2D light) : GameObject
    {
        protected override void OnUpdate(float deltaTime)
        {
            var direction = new Vector2((Input.IsDown(Key.D) ? 1 : 0) - (Input.IsDown(Key.A) ? 1 : 0),
                (Input.IsDown(Key.S) ? 1 : 0) - (Input.IsDown(Key.W) ? 1 : 0));
            if (direction.LengthSquared() > 0)
                Transform.Position += Vector2.Normalize(direction) * (65 * deltaTime);
            Transform.Position = Vector2.Clamp(Transform.Position, new(-150, -90), new(150, 90));
            Scene!.Camera.Position = Transform.Position;
            light.Transform.Position = Transform.Position;
        }

        protected override void OnDraw() => Draw2D.Rectangle(Transform.Position - new Vector2(4), new(8), new(115, 210, 255));
    }

    private sealed class Controls(Action update) : GameObject
    {
        protected override void OnUpdate(float deltaTime) => update();
    }
}
