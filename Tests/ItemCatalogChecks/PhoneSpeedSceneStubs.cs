using AgeOfAgi.Npcs.Stories;

namespace Febucci.UI.Core
{
    internal class TypewriterCore
    {
        internal float Speed = 1f;
        internal void SetTypewriterSpeed(float value)
        {
            MainlinePhoneSettingSpeedPatch.Prefix(this, value, Speed);
            Speed = value;
        }
    }
}

internal sealed class DialoguePhoneUIManager
{
    internal static DialoguePhoneUIManager Instance = new();
    internal readonly TextBubble clientBubble = new(), playerBubble = new();
    internal void DisplayClientText(Dialogue dialogue) { }
    internal void DisplayerPlayerText(Dialogue dialogue) { }
}

internal sealed partial class StoreUIManager
{
    internal readonly Febucci.UI.Core.TypewriterCore clientTypewriter = new();
    // Chosen inputs represent the result of the native option/locale calculation.
    internal float FixtureTypingSpeed = 0.42f;
    internal void SetTypewriterSpeed() => clientTypewriter.SetTypewriterSpeed(FixtureTypingSpeed);
}
