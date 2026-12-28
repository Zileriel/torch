using System.Text.Json;

namespace Torch;

public interface ISceneSerializable
{
    JsonElement SaveState();
    void LoadState(JsonElement state);
}
