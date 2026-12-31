using System;
using System.Reflection;
using MaterialWasm;
using MaterialTests.Razor;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace MaterialTests;

/// <summary>
/// The dialog and the snackbar service write into one host on the page, through a
/// static field. A host that leaves the page must clear that field, or the host
/// and its tree stay in memory, and a later Show writes into a host that the page
/// no longer shows. The renderer of the page is global, so the test joins the
/// session collection and no other test paints beside it.
/// </summary>
[Collection("session")]
public sealed class HostTests
{
    [Fact]
    public void ADialogHostThatLeavesThePageLetsGoOfTheServiceField()
    {
        var field = ServiceField(typeof(MaterialTests.Razor.DialogHost));
        var page = new HostPage<MaterialTests.Razor.DialogHost>();

        DomBackend.Created.Clear();
        new PageRenderer(page).Mount("#app");

        // The host of the page holds the service while it is on the page.
        Assert.NotNull(field.GetValue(null));

        page.Show = false;
        PageRenderer.PaintIfMounted();

        // A second paint does not put the host back.
        Assert.Null(field.GetValue(null));

        PageRenderer.PaintIfMounted();
        Assert.Null(field.GetValue(null));
    }

    [Fact]
    public void ASnackbarHostThatLeavesThePageLetsGoOfTheServiceField()
    {
        var field = ServiceField(typeof(SnackbarHost));
        var page = new HostPage<SnackbarHost>();

        DomBackend.Created.Clear();
        new PageRenderer(page).Mount("#app");

        Assert.NotNull(field.GetValue(null));

        page.Show = false;
        PageRenderer.PaintIfMounted();

        Assert.Null(field.GetValue(null));

        PageRenderer.PaintIfMounted();
        Assert.Null(field.GetValue(null));
    }

    /// <summary>The static field through which a service writes into its host.</summary>
    private static FieldInfo ServiceField(Type host) =>
        host.GetField("_current", BindingFlags.Static | BindingFlags.NonPublic)
        ?? throw new InvalidOperationException("The host " + host.Name + " has no service field.");

    /// <summary>A page that shows one host only while Show is true.</summary>
    private sealed class HostPage<THost> : ComponentBase
        where THost : ComponentBase, new()
    {
        public bool Show { get; set; } = true;

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            // The host sits under an element, as it does in a page. The page
            // renders it while it fills the element, not in Build.
            builder.OpenElement(0, "div");

            if (Show)
            {
                builder.OpenComponent<THost>(1);
                builder.CloseComponent();
            }

            builder.CloseElement();
        }
    }
}
