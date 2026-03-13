using Godot;
using MegaCrit.Sts2.Core.Modding;
using MegaCrit.Sts2.Core.Nodes;

namespace Transfer;

[ModInitializer(nameof(Initialize))]
public static class TransferMod
{
    public static void Initialize()
    {
        NGame.Instance?.CallDeferred(Node.MethodName.AddChild, new TransferPanel());
    }
}
