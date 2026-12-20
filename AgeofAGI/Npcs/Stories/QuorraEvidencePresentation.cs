namespace AgeOfAgi.Npcs.Stories
{
    internal static class QuorraEvidencePresentation
    {
        internal const string PresentedFlag = "evidence_presented";

        internal static bool TryPresent() => StoryEvidencePresentation.TryPresent(
            ModConstants.ModId + ".doctor_transfer_cancelled", ModConstants.ModId + ".doctor_reappointed");
    }
}
