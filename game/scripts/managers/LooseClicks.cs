using Godot;

/// <summary>
/// Hears the left clicks in the game picture that nothing claimed. It has to
/// live inside the picture: physics picking is on there, and that swallows
/// every unclaimed click before the root, and so GameUI, could see it.
/// </summary>
public partial class LooseClicks : Node
{
    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
            GameUI.Instance?.OnLooseClick(GetViewport().GetMousePosition());
    }
}
