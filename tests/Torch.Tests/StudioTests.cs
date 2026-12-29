using Torch.Editor.Core;
using System.Text.Json.Nodes;
namespace Torch.Tests;

public class StudioTests
{
    [Theory]
    [InlineData(-12,-16)]
    [InlineData(12,16)]
    [InlineData(17.2,16)]
    public void AbsoluteSnap(double raw,double expected)
    {
        Assert.Equal(expected,Editing.Snap(raw,8,true));
        Assert.Equal(raw,Editing.Snap(raw,8,false));
    }
    [Fact]
    public void OrderAndWidgetsPersistAndUndo()
    {
        var d=SceneDocument.Create();
        var a=d.Add("one","editor.shape"); var b=d.Add("two","editor.shape");
        Editing.Reorder(d,b,a,false);
        Assert.True(d.Find(b)!["drawOrder"]!.GetValue<int>()>d.Find(a)!["drawOrder"]!.GetValue<int>());
        Editing.AddWidget(d,"Button",20,40);
        Assert.Equal("Button1",new SceneDocument(d.Serialize()).Root["ui"]![0]!["name"]!.ToString());
        d.Undo(); Assert.Null(d.Root["ui"]);
        var state=new JsonObject();
        Assert.Throws<ArgumentException>(()=>Editing.Attach(state,"a.cs",2,3));
        Editing.Attach(state,"a.png",2,3);
        Assert.Equal("a.png",state["texture"]!.ToString());
    }
}
