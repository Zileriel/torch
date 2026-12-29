using System.Text.Json.Nodes;
using Torch.Editor.Core;
using Torch.Tooling;

namespace Torch.Tests;

public sealed class EditorDocumentTests
{
    [Fact]
    public void CameraViewportAndWorldBoundsRoundTripIndependently()
    {
        var doc=SceneDocument.Create();
        doc.Edit(root=>{
            root["sceneSize"]=new JsonArray(2048,1024);
            root["camera"]!["viewport"]=new JsonArray(0,0,640,360);
            root["camera"]!["zoom"]=2;
        });
        using var stream=new MemoryStream(System.Text.Encoding.UTF8.GetBytes(doc.Serialize()));
        var registry=new ObjectRegistry();
        using var scene=SceneSerializer.Load(stream,registry);
        Assert.Equal(new System.Numerics.Vector2(2048,1024),scene.WorldSize);
        Assert.Equal(new Viewport(0,0,640,360),scene.Camera.Viewport);
        Assert.Equal(2,scene.Camera.Zoom);
        using var output=new MemoryStream();
        SceneSerializer.Save(scene,registry,output);
        output.Position=0;
        using var reopened=SceneSerializer.Load(output,registry);
        Assert.Equal(scene.WorldSize,reopened.WorldSize);
        Assert.Equal(scene.Camera.Viewport,reopened.Camera.Viewport);
        doc.Undo();
        Assert.Null(doc.Root["sceneSize"]);
    }

    [Fact]
    public void RenamingSpriteUpdatesReferencesAndUndoWithoutChangingNames()
    {
        var root=Directory.CreateTempSubdirectory("torch-rename-").FullName;
        try
        {
            var scene=SceneDocument.Create();
            var id=scene.Add("old.png","editor.shape",state:new JsonObject { ["texture"]="old.png" });
            scene.Save(Path.Combine(root,"level.scene.json"));
            scene.Set(id,"rotation",JsonValue.Create(45));
            File.WriteAllText(Path.Combine(root,"old.png"),"placeholder");
            File.WriteAllText(Path.Combine(root,"hero.object.json"),"""{"texture":"old.png"}""");
            Assert.Throws<InvalidOperationException>(()=>AssetRename.Move(root,"old.png","new.png",[Path.Combine(root,"hero.object.json")]));
            Assert.True(File.Exists(Path.Combine(root,"old.png")));
            AssetRename.Move(root,"old.png","new.png",[]);
            scene.RemapAsset("old.png","new.png");
            scene.Undo();
            Assert.False(scene.Dirty);
            Assert.Equal("new.png",scene.Find(id)!["state"]!["texture"]!.ToString());
            Assert.Equal("old.png",scene.Find(id)!["name"]!.ToString());
            Assert.Equal(scene.Serialize(),File.ReadAllText(scene.Path!));
            Assert.Contains("new.png",File.ReadAllText(Path.Combine(root,"hero.object.json")));
        }
        finally { Directory.Delete(root,true); }
    }

    [Fact]
    public void TypedPlacementAndTileStrokeUndo()
    {
        Assert.Equal("Assets", SceneDocument.LayerFor("Image"));
        Assert.Equal("Instances", SceneDocument.LayerFor("Object"));
        Assert.Null(SceneDocument.LayerFor("Script"));
        var doc = SceneDocument.Create();
        doc.PaintTiles("grass.tileset.json","grass.png",16,0,0,[(0,0),(16,0),(0,0)],false);
        Assert.Equal(2,doc.Objects.Count);
        Assert.All(doc.Objects, o => Assert.Equal("Tiles", SceneDocument.LayerOf(o!.AsObject())));
        doc.PaintTiles("grass.tileset.json","grass.png",16,16,0,[(0,0)],false);
        Assert.Equal(2,doc.Objects.Count);
        doc.PaintTiles("grass.tileset.json","grass.png",16,0,0,[(0,0),(16,0)],true);
        Assert.Empty(doc.Objects);
        doc.Undo();
        Assert.Equal(2,doc.Objects.Count);
    }

    [Fact]
    public void GroupsPersistWithoutChangingTransformHierarchyAndSupportUndo()
    {
        var doc = SceneDocument.Create();
        var root = doc.Add("Building", "game.building");
        var child = doc.Add("Door", "game.door");
        doc.Set(child, "parent", JsonValue.Create(root));
        var group = doc.AddGroup("Architecture");
        doc.SetGroup(root, group);
        Assert.Null(doc.Find(root)!["parent"]);
        Assert.Equal(root, doc.Find(child)!["parent"]!.GetValue<int>());
        Assert.Throws<ArgumentException>(() => doc.SetGroup(child, group));
        doc.RenameGroup(group, "Buildings");
        var reopened = new SceneDocument(doc.Serialize());
        Assert.Equal("Buildings", Assert.Single(reopened.Groups).Name);
        Assert.Equal(group, reopened.Find(root)!["editorGroup"]!.GetValue<string>());
        doc.RemoveGroup(group);
        Assert.Empty(doc.Groups);
        Assert.Null(doc.Find(root)!["editorGroup"]);
        doc.Undo();
        Assert.Equal(group, Assert.Single(doc.Groups).Id);
        Assert.Equal(group, doc.Find(root)!["editorGroup"]!.GetValue<string>());
        doc.Redo();
        Assert.Empty(doc.Groups);
    }

    [Fact]
    public void EditsUndoRedoAndPreserveUnknownFields()
    {
        var doc = SceneDocument.Create();
        var id = doc.Add("Parent", "game.parent");
        doc.Set(id, "custom", new JsonObject { ["value"] = 42 });
        Assert.True(doc.Dirty);
        doc.Undo();
        Assert.Null(doc.Find(id)!["custom"]);
        doc.Redo();
        Assert.Equal(42, doc.Find(id)!["custom"]!["value"]!.GetValue<int>());
        doc.Undo();
        doc.Set(id, "name", JsonValue.Create("Renamed"));
        Assert.False(doc.CanRedo);
    }

    [Fact]
    public void RejectsCyclesAndDeletesDescendants()
    {
        var doc = SceneDocument.Create();
        var parent = doc.Add("Parent", "game.parent");
        var child = doc.Add("Child", "game.child");
        doc.Set(child, "parent", JsonValue.Create(parent));
        Assert.Throws<InvalidDataException>(() => doc.Set(parent, "parent", JsonValue.Create(child)));
        Assert.Null(doc.Find(parent)!["parent"]);
        doc.Delete(parent);
        Assert.Empty(doc.Objects);
        doc.Undo();
        Assert.Equal(2, doc.Objects.Count);
    }

    [Fact]
    public void SavesAndReopensWithoutLosingState()
    {
        var directory = Directory.CreateTempSubdirectory("torch-editor-test-").FullName;
        try
        {
            var path = Path.Combine(directory, "test.scene.json");
            var doc = SceneDocument.Create();
            doc.Add("Object", "game.object", 3.5, -8);
            doc.Save(path);
            Assert.False(doc.Dirty);
            var reopened = new SceneDocument(File.ReadAllText(path), path);
            Assert.Equal(doc.Serialize(), reopened.Serialize());
            reopened.Undo();
            Assert.Single(reopened.Objects);
        }
        finally { Directory.Delete(directory, true); }
    }

    [Fact]
    public void IndexTracksReferencesTagsAndChanges()
    {
        var directory = Directory.CreateTempSubdirectory("torch-index-test-").FullName;
        try
        {
            File.WriteAllText(Path.Combine(directory, "hero.png"), "image");
            File.WriteAllText(Path.Combine(directory, "level.scene.json"), """{"texture":"hero.png"}""");
            ProjectIndex.SetTags(directory, "hero.png", [" player ", "player"]);
            var first = ProjectIndex.Scan(directory);
            Assert.Equal(["hero.png"], first.Single(a => a.Kind == "Scene").Dependencies);
            Assert.Equal(["player"], first.Single(a => a.Kind == "Image").Tags);
            File.WriteAllText(Path.Combine(directory, "level.scene.json"), """{"texture":"missing.png"}""");
            Assert.Empty(ProjectIndex.Scan(directory).Single(a => a.Kind == "Scene").Dependencies);
        }
        finally { Directory.Delete(directory, true); }
    }

    [Fact]
    public void PreviewGeometryIsDeterministic()
    {
        Assert.Equal(PixelArt.Build("ground", 80, 80, 12), PixelArt.Build("ground", 80, 80, 12));
        Assert.NotEmpty(PixelArt.Build("building", 100, 80));
    }

    [Fact]
    public void BuildProfileRejectsUnknownTarget()
    {
        var file = Path.GetTempFileName();
        try
        {
            File.WriteAllText(file, """{"version":1,"runtime":"unknown"}""");
            Assert.Throws<InvalidDataException>(() => DesktopPackager.ReadProfile(file));
        }
        finally { File.Delete(file); }
    }
}
