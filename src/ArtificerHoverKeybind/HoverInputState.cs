namespace ArtificerHoverKeybind;

// Unity-independent input bookkeeping. Update samples edges; physics consumes them once.
internal sealed class HoverInputState
{
    private bool armed;
    private bool wasHeld;
    private bool held;
    private bool pendingToggle;
    private bool toggled;
    private bool? toggleMode;

    public void Reset()
    {
        armed = false;
        wasHeld = held = pendingToggle = toggled = false;
        toggleMode = null;
    }

    public void Sample(bool shortcutHeld, bool useToggle, bool allowed, bool grounded)
    {
        if (!allowed)
        {
            Reset();
            return;
        }

        if (toggleMode != useToggle)
        {
            Reset();
            toggleMode = useToggle;
        }

        // Do not turn a key used in a menu (or before a state change) into a new press.
        if (!armed)
        {
            armed = !shortcutHeld;
            return;
        }

        held = shortcutHeld;
        if (grounded)
        {
            pendingToggle = toggled = false;
        }
        else if (useToggle && shortcutHeld && !wasHeld)
        {
            // Preserve the parity of multiple taps between physics ticks.
            pendingToggle = !pendingToggle;
        }

        wasHeld = shortcutHeld;
    }

    public bool Consume(bool grounded)
    {
        if (grounded)
        {
            pendingToggle = toggled = false;
            return false;
        }

        if (pendingToggle)
        {
            toggled = !toggled;
            pendingToggle = false;
        }

        return armed && (toggleMode == true ? toggled : held);
    }
}
