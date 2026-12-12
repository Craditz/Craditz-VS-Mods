#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Cairo;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
namespace FeralKinshipCompanions;
internal sealed class GuiDialogAnimalCourierSend : GuiDialog
{
    public override string? ToggleKeyCombinationCode => null;
    public override bool UnregisterOnClose => true;
    public override double DrawOrder => 2.1;
    // Input order is ascending, unlike draw order. Stay ahead of chat (1.1)
    // and ordinary dialogs (0.5), while preserving the Escape menu's priority.
    public override double InputOrder => 0.25;
    public override bool CaptureAllInputs() => IsOpened();

    public override void OnGuiOpened()
    {
        base.OnGuiOpened();
        SingleComposer.FocusElement(SingleComposer.GetTextInput("message").TabIndex);
    }

    internal GuiDialogAnimalCourierSend(ICoreClientAPI api, IReadOnlyList<PackPlayerChoice> players,
        Action<string, string> send) : base(api)
    {
        string selected = players[0].Uid;
        FeralKinshipCompanionUiSettings.EnsureLoaded(api);
        var bounds = ElementBounds.Fixed(0, 0, 650, 270);
        void Send()
        {
            string message = CourierMessage.Normalize(SingleComposer.GetTextInput("message").GetText());
            TryClose(); send(selected, message);
        }
        SingleComposer = api.Gui.CreateCompo("feralkinship-courier-send", ElementStdBounds.AutosizedMainDialog
                .WithAlignment(EnumDialogArea.CenterMiddle))
            .AddCompanionDialogBG(bounds).AddDialogTitleBar("Send animal courier to", () => TryClose())
            .BeginChildElements(bounds)
            .AddInteractiveElement(new CourierSendSurface(api, ElementBounds.Fixed(0, 0, 650, 270), Send,
                () => SingleComposer.ReCompose()), "courier-send")
            .AddDropDown(players.Select(p => p.Uid).ToArray(), players.Select(p => p.Name).ToArray(), 0,
                (uid, enabled) => { if (enabled) selected = uid; },
                ElementBounds.Fixed(24, 78, 602, 28), CairoFont.WhiteSmallText(), "player")
            .AddTextInput(ElementBounds.Fixed(24, 148, 602, 34), null,
                CairoFont.TextInput().WithFontSize((float)FeralKinshipCompanionUiSettings.ScaleFont(16)), "message")
            .EndChildElements().Compose();
        SingleComposer.GetTextInput("message").SetMaxLength(CourierMessage.MaxLength);
    }
}

internal sealed class CourierSendSurface : GuiElementFeralKinshipScaledSurface
{
    protected override double DesignWidth => 650;
    protected override double DesignHeight => 270;
    private readonly Action send;
    private readonly Action recompose;
    private bool submitted;
    private int revision = -1;
    private double textScale;
    internal CourierSendSurface(ICoreClientAPI api, ElementBounds bounds, Action send, Action recompose) : base(api, bounds)
    { this.send = send; this.recompose = recompose; }
    public override void ComposeElements(Context ctx, ImageSurface surface)
    {
        Bounds.CalcWorldBounds();
        ctx.Save();ctx.Translate(Bounds.drawX,Bounds.drawY);ScaleCanvas(ctx);
        Draw(ctx);ctx.Restore();
        revision=FoxGuiTheme.ThemeRevision;textScale=FeralKinshipCompanionUiSettings.TextScale;
    }
    public override void RenderInteractiveElements(float dt)
    {
        // Native text fields compose their borders into the static layer. Never
        // paint a full-screen interactive texture over those borders/textures.
        if (revision != FoxGuiTheme.ThemeRevision || textScale != FeralKinshipCompanionUiSettings.TextScale) recompose();
    }
    public override void OnMouseDownOnElement(ICoreClientAPI api, MouseEvent e)
    {
        if (e.Button != EnumMouseButton.Left) return;
        double x = CanvasMouseX(e.X), y = CanvasMouseY(e.Y);
        if (HandleFontScaleClick(x, y)) { e.Handled = true; recompose(); return; }
        if (x >= 336 && x <= 626 && y >= 220 && y <= 256)
        {
            e.Handled = true;
            if(submitted)return;
            submitted=true;FoxGuiTheme.PlayAction(api);
            // GuiManager requests focus after this mouse event. Close only once
            // it has finished; unregistering inside the event logs a focus error.
            api.Event.RegisterCallback(_=>send(),1);
        }
    }
    private void Draw(Context c)
    {
        FoxGuiTheme.DrawJournal(c, 650, 270, FoxGuiSurfaceKind.Companion); FoxGuiTheme.DrawWindowControls(c, api, 650);
        CourierOfferSurface.Text(c, "Send animal courier", 18, 29, 20, FoxGuiTheme.Text);
        FoxGuiTheme.DrawSectionRule(c, 18, 43, 614);
        CourierOfferSurface.Text(c, "Recipient", 24, 66, 15, FoxGuiTheme.Accent);
        CourierOfferSurface.Text(c, "Delivery message (optional, up to 240 characters)", 24, 134, 14, FoxGuiTheme.Text);
        CourierOfferSurface.Text(c, "Leave blank for the usual delivery greeting.", 24, 205, 13, FoxGuiTheme.Muted);
        FoxGuiTheme.DrawButtonSurface(c, 336, 220, 290, 36, true);
        CourierOfferSurface.Text(c, "Send courier", 354, 244, 17, FoxGuiTheme.Text);
    }
}

internal sealed class GuiDialogAnimalCourier:GuiDialog
{
    public override string? ToggleKeyCombinationCode=>null;
    public override bool UnregisterOnClose=>true;
    public override double DrawOrder=>2.2;
    public override double InputOrder=>0.25;
    internal GuiDialogAnimalCourier(ICoreClientAPI api,AnimalCourierReply offer,Action<bool> respond):base(api)
    {
        var b=ElementBounds.Fixed(0,0,650,550);
        SingleComposer=api.Gui.CreateCompo("feralkinship-animal-courier",ElementStdBounds.AutosizedMainDialog.WithAlignment(EnumDialogArea.CenterMiddle))
            .AddCompanionDialogBG(b).AddDialogTitleBar(offer.Title,()=>TryClose()).BeginChildElements(b)
            .AddInteractiveElement(new CourierOfferSurface(api,ElementBounds.Fixed(0,0,650,550),offer,accept=>{respond(accept);TryClose();}),"courier-offer")
            .EndChildElements().Compose();
    }
}
internal sealed class CourierOfferSurface:GuiElementFeralKinshipScaledSurface
{
    protected override double DesignWidth=>650;
    protected override double DesignHeight=>550;
    private readonly AnimalCourierReply offer;
    private readonly Action<bool> respond;
    private bool responded;
    private double scroll;
    private double contentHeight;
    private int texture;
    private int revision = -1;
    private double textScale;
    internal CourierOfferSurface(ICoreClientAPI api,ElementBounds b,AnimalCourierReply offer,Action<bool> respond):base(api,b)
    {this.offer=offer;this.respond=respond;}
    public override void ComposeElements(Context c,ImageSurface s){Bounds.CalcWorldBounds();Redraw();}
    public override void RenderInteractiveElements(float dt){if(revision!=FoxGuiTheme.ThemeRevision||textScale!=FeralKinshipCompanionUiSettings.TextScale)Redraw();if(texture>0)Render2DTexture(texture,Bounds);}
    public override void OnMouseWheel(ICoreClientAPI a,MouseWheelEventArgs e)
    {scroll=Math.Clamp(scroll-(e.deltaPrecise!=0?e.deltaPrecise:e.delta)*30,0,Math.Max(0,contentHeight-270));Redraw();e.SetHandled();}
    public override void OnMouseDownOnElement(ICoreClientAPI a,MouseEvent e)
    {
        if(e.Button!=EnumMouseButton.Left)return;
        double x=CanvasMouseX(e.X),y=CanvasMouseY(e.Y);
        if(HandleFontScaleClick(x,y)){e.Handled=true;Redraw();return;}
        if(y>=486&&y<=530&&(x>=24&&x<=310||x>=336&&x<=626))
        {
            e.Handled=true;if(responded)return;responded=true;
            bool accept=x<=310;
            api.Event.RegisterCallback(_=>respond(accept),1);
        }
    }
    internal static void Text(Context c,string text,double x,double y,double size,double[] color)
    {using var f=CairoFont.WhiteSmallText().WithFontSize((float)FeralKinshipCompanionUiSettings.ScaleFont(size));f.Color=color;f.SetupContext(c);c.MoveTo(x,y);c.ShowText(text);}
    private void Redraw()
    {
        using var image=new ImageSurface(Format.Argb32,Math.Max(1,(int)Bounds.OuterWidth),Math.Max(1,(int)Bounds.OuterHeight));
        using var c=new Context(image);ScaleCanvas(c);
        FoxGuiTheme.DrawJournal(c,650,550,FoxGuiSurfaceKind.Companion);FoxGuiTheme.DrawWindowControls(c,api,650);
        Text(c,offer.Title,18,29,20,FoxGuiTheme.Text);FoxGuiTheme.DrawSectionRule(c,18,43,614);
        Text(c,"A special delivery has arrived!",24,66,21,FoxGuiTheme.Accent);
        // Long sender/animal names wrap instead of pushing item rows offscreen.
        string line="";int row=0;
        foreach(string word in offer.Message.Split(' '))
        {if((line+word).Length>63){Text(c,line,24,98+row++*23,16,FoxGuiTheme.Text);line="";}line+=word+" ";}
        Text(c,line,24,98+row*23,16,FoxGuiTheme.Text);
        FoxGuiTheme.DrawPanel(c,18,160,614,284,true);
        using var noteFont=CairoFont.WhiteSmallText().WithFontSize((float)FeralKinshipCompanionUiSettings.ScaleFont(16));
        noteFont.Color=FoxGuiTheme.Text;noteFont.SetupContext(c);
        var noteLines=WrapMessage(CourierMessage.Normalize(offer.DeliveryMessage),text=>c.TextExtents(text).XAdvance);
        double noteLine=FeralKinshipCompanionUiSettings.ScaleFont(23),itemLine=FeralKinshipCompanionUiSettings.ScaleFont(30);
        double noteHeight=noteLines.Count==0?0:noteLines.Count*noteLine+14;
        contentHeight=noteHeight+offer.Items.Count*itemLine;
        scroll=Math.Clamp(scroll,0,Math.Max(0,contentHeight-270));
        c.Save();c.Rectangle(24,166,602,270);c.Clip();
        for(int i=0;i<noteLines.Count;i++)Text(c,noteLines[i],32,188+i*noteLine-scroll,16,FoxGuiTheme.Accent);
        for(int i=0;i<offer.Items.Count;i++)Text(c,offer.Items[i],32,188+noteHeight+i*itemLine-scroll,16,FoxGuiTheme.Text);
        c.Restore();
        Text(c,"The courier will wait up to 90 seconds.",24,456,12,FoxGuiTheme.Muted);
        Text(c,"Anything that doesn't fit will be placed at your feet.",24,476,14,FoxGuiTheme.Muted);
        FoxGuiTheme.DrawButtonSurface(c,24,486,286,44,true);Text(c,"Accept delivery",42,514,17,FoxGuiTheme.Text);
        FoxGuiTheme.DrawButtonSurface(c,336,486,290,44,true);Text(c,"Send them home",354,514,17,FoxGuiTheme.Text);
        generateTexture(image,ref texture);
        revision=FoxGuiTheme.ThemeRevision;textScale=FeralKinshipCompanionUiSettings.TextScale;
    }

    // Measure actual glyphs; even a single long word stays inside the scroll panel.
    internal static List<string> WrapMessage(string message,System.Func<string,double> measure)
    {
        var lines=new List<string>();
        if(message.Length==0)return lines;
        string line="Message: ";
        var elements=StringInfo.GetTextElementEnumerator(message);
        while(elements.MoveNext())
        {
            string element=elements.GetTextElement();
            if(measure(line+element)>586 && line.Length>0){lines.Add(line);line="";}
            line+=element;
        }
        if(line.Length>0)lines.Add(line);
        return lines;
    }
    public override void Dispose(){if(texture>0)api.Render.GLDeleteTexture(texture);texture=0;base.Dispose();}
}
