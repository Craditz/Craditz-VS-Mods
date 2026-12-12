#nullable disable

using Cairo;

namespace FeralKinshipCompanions;

internal sealed partial class GuiElementFeralKinshipFoxPackSurface
{
    private void DrawPackTalentsOverview(Context ctx, FoxPackStatePacket current)
    {
        JournalTalent[] talents = JournalTalentPresentation.Pack(current.UnlockedPackTalents,
            current.PermanentRangeRank, current.PermanentExpeditionCapacityRank, current.PackPoints);
        talentJournal.Draw(ctx, new JournalRect(18, ContentY, 1144, 635), CompanionLang.Get("journal-pack-talents"),
            current.PackPoints, talents, talents, false,
            id => system.SendFoxSocialAction(sourceEntityId, FoxSocialRequestAction.UnlockPackTalent, id), null);
    }

    private void HandlePackTalentsOverviewClick(double x, double y)
    {
        if (talentJournal.Click(x, y)) Redraw();
    }
}
