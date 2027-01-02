using System.Linq;
using mbi.window.pages;

namespace mbi.window.web
{
    internal static class ItemListView
    {
        internal static string Message(string page, ItemListBody body) =>
            WebMessages.Message(WebMessages.ItemList).Add("page", page).Add("caption", body.Caption)
                .Add("pricing", body.Picker?.Pricing ?? "")
                .Add("preferredSource", body.Picker?.PreferredSource ?? "")
                .Add("catalogue", body.Picker?.Entries.Select(Entry) ?? Enumerable.Empty<JsonText>())
                .Add("items", body.Items.Select(Line)).Add("library", body.Library.Select(Line))
                .Add("favorites", body.Favorites.Select(Line)).Add("fields", body.Fields)
                .Add("selected", body.Selected ?? "").Add("readOnly", body.ReadOnly ?? "").ToString();

        private static JsonText Entry(CatalogueEntry item) =>
            new JsonText().Add("key", item.Key).Add("unit", item.Unit).Add("path", item.Category)
                .Add("aliases", item.Aliases).Add("measurement", item.Measurement)
                .Add("included", item.Included).Add("excluded", item.Excluded)
                .Add("variants", item.Variants.Select(v => new JsonText()
                    .Add("key", v.Key).Add("code", v.Code).Add("text", v.Text)
                    .Add("source", v.Source).Add("country", v.Country).Add("edition", v.Edition)));

        private static JsonText Line(ItemLine line) =>
            new JsonText().Add("key", line.Key).Add("code", line.Code).Add("description", line.Description)
                .Add("unit", line.Unit).Add("rate", line.Rate).Add("quantity", line.Quantity)
                .Add("total", line.Total).Add("search", line.Search)
                .Add("descriptionKey", line.DescriptionKey ?? "").Add("settings", line.Settings).Add("analysis", line.Analysis);
    }
}
