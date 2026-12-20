namespace RTT.Core.Events
{
    public readonly struct PauseToggledEvent
    {
        public readonly bool IsPaused;
        public PauseToggledEvent(bool isPaused) => IsPaused = isPaused;
    }

    public enum PauseMenuAction { Resume, Restart, Quit }

    public readonly struct PauseMenuRequestedEvent
    {
        public readonly PauseMenuAction Action;
        public PauseMenuRequestedEvent(PauseMenuAction action) => Action = action;
    }

    public readonly struct ToggleHelpEvent { }
}
