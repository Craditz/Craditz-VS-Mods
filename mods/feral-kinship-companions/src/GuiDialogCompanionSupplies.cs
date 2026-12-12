#nullable enable

using System;
using System.Linq;
using Vintagestory.API.Client;

namespace FeralKinshipCompanions;

internal sealed class GuiDialogCompanionSupplies : GuiDialog
{
    public override string? ToggleKeyCombinationCode => null;
    public override bool UnregisterOnClose => true;

    internal GuiDialogCompanionSupplies(ICoreClientAPI api, long entityId, Action<string, SupplyAmount> submit)
        : base(api)
    {
        string[] keys = CompanionSupplyRequest.Choices.Select(choice => choice.Key).ToArray();
        string[] names = keys.Select(key => CompanionLang.Get("supply-item-" + key)).ToArray();
        string[] amounts = Enum.GetNames<SupplyAmount>();
        string item = keys[0];
        SupplyAmount amount = SupplyAmount.One;
        var canvas = ElementBounds.Fixed(0, 0, 474, 225);
        var position = ElementStdBounds.AutosizedMainDialog.WithAlignment(EnumDialogArea.CenterMiddle);
        SingleComposer = api.Gui.CreateCompo("companion-supplies-" + entityId, position)
            .AddCompanionDialogBG(canvas)
            .AddDialogTitleBar(CompanionLang.Get("ui-bring-me-things"), () => TryClose())
            .BeginChildElements(canvas)
            .AddStaticText(CompanionLang.Get("ui-supply-description"), CairoFont.WhiteSmallText(),
                ElementBounds.Fixed(20, 32, 430, 46))
            .AddDropDown(keys, names, 0, (value, selected) => { if (selected) item = value; },
                ElementBounds.Fixed(20, 85, 434, 28), CairoFont.WhiteSmallText(), "supply-item")
            .AddDropDown(amounts, amounts.Select(name => CompanionLang.Get("supply-amount-" + name)).ToArray(), 0,
                (value, selected) => { if (selected) amount = Enum.Parse<SupplyAmount>(value); },
                ElementBounds.Fixed(20, 127, 434, 28), CairoFont.WhiteSmallText(), "supply-amount")
            .AddSmallButton(CompanionLang.Get("ui-request-supplies"), () =>
                {
                    submit(item, amount);
                    TryClose();
                    return true;
                }, ElementBounds.Fixed(20, 176, 434, 34), EnumButtonStyle.Normal, "request-supplies")
            .EndChildElements()
            .Compose();
    }
}
