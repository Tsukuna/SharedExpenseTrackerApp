using System;
using Microsoft.AspNetCore.Html;

namespace SharedExpenseTrackerApp.WebMvcApp.Helpers
{
    public static class IconHelper
    {
        public enum CategoryType
        {
            Wifi,
            Utilities,
            Transport,
            Groceries,
            Food,
            Drinks,
            Coffee,
            Entertainment,
            Housing,
            Health,
            General
        }

        /// <summary>
        /// Detects the semantic category from category string and expense name,
        /// supporting English keywords and Burmese expense titles.
        /// </summary>
        public static CategoryType DetectCategory(string? category, string? expenseName)
        {
            var text = ((category ?? "") + " " + (expenseName ?? "")).ToLowerInvariant();

            // 1. Wifi & Internet
            if (text.Contains("wifi") || text.Contains("internet") || text.Contains("router") ||
                text.Contains("broadband") || text.Contains("fiber") || text.Contains("ဝိုင်ဖိုင်") || text.Contains("လိုင်း"))
            {
                return CategoryType.Wifi;
            }

            // 2. Drinks & Alcohol (check before food to prioritize beer/bars)
            if (text.Contains("beer") || text.Contains("alcohol") || text.Contains("liquor") ||
                text.Contains("wine") || text.Contains("cocktail") || text.Contains("bar") ||
                text.Contains("pub") || text.Contains("whisky") || text.Contains("အရက်") ||
                text.Contains("ဘီယာ") || text.Contains("သောက်စရာ"))
            {
                return CategoryType.Drinks;
            }

            // 3. Coffee & Tea
            if (text.Contains("coffee") || text.Contains("cafe") || text.Contains("tea") ||
                text.Contains("espresso") || text.Contains("latte") || text.Contains("starbucks") ||
                text.Contains("ကော်ဖီ") || text.Contains("လက်ဖက်ရည်"))
            {
                return CategoryType.Coffee;
            }

            // 4. Groceries & Supermarkets
            if (text.Contains("grocer") || text.Contains("supermarket") || text.Contains("mart") ||
                text.Contains("market") || text.Contains("store") || text.Contains("vegetable") ||
                text.Contains("fruit") || text.Contains("salad") || text.Contains("အသီးအရွက်") ||
                text.Contains("စျေး") || text.Contains("ဈေး") || text.Contains("ကုန်စုံ") ||
                text.Contains("ဟင်းသီးဟင်းရွက်"))
            {
                return CategoryType.Groceries;
            }

            // 5. Food & Dining
            if (text.Contains("food") || text.Contains("dining") || text.Contains("dinner") ||
                text.Contains("lunch") || text.Contains("breakfast") || text.Contains("pizza") ||
                text.Contains("meal") || text.Contains("eat") || text.Contains("restaurant") ||
                text.Contains("burger") || text.Contains("snack") || text.Contains("ထမင်း") ||
                text.Contains("စားသောက်") || text.Contains("မုန့်") || text.Contains("နေ့လည်စာ") ||
                text.Contains("ညစာ") || text.Contains("မနက်စာ"))
            {
                return CategoryType.Food;
            }

            // 6. Transport & Commute
            if (text.Contains("bus") || text.Contains("transport") || text.Contains("taxi") ||
                text.Contains("cab") || text.Contains("grab") || text.Contains("fuel") ||
                text.Contains("gas") || text.Contains("petrol") || text.Contains("car") ||
                text.Contains("flight") || text.Contains("train") || text.Contains("commute") ||
                text.Contains("ride") || text.Contains("ဘတ်စ်ကား") || text.Contains("ကားခ") ||
                text.Contains("တက္ကစီ") || text.Contains("ဆီဖိုး") || text.Contains("ရထား") ||
                text.Contains("လေယာဉ်"))
            {
                return CategoryType.Transport;
            }

            // 7. Utilities & Power & Water
            if (text.Contains("bill") || text.Contains("utility") || text.Contains("utilities") ||
                text.Contains("electric") || text.Contains("power") || text.Contains("water") ||
                text.Contains("light") || text.Contains("gas bill") || text.Contains("မီးဖိုး") ||
                text.Contains("ရေဖိုး") || text.Contains("မီတာခ") || text.Contains("ဖုန်းဘေ"))
            {
                return CategoryType.Utilities;
            }

            // 8. Entertainment & Movies
            if (text.Contains("ticket") || text.Contains("movie") || text.Contains("cinema") ||
                text.Contains("game") || text.Contains("gaming") || text.Contains("show") ||
                text.Contains("party") || text.Contains("concert") || text.Contains("entertainment") ||
                text.Contains("fun") || text.Contains("film") || text.Contains("ရုပ်ရှင်") ||
                text.Contains("ပျော်ပွဲ") || text.Contains("ကစား"))
            {
                return CategoryType.Entertainment;
            }

            // 9. Housing & Rent
            if (text.Contains("rent") || text.Contains("house") || text.Contains("home") ||
                text.Contains("apartment") || text.Contains("room") || text.Contains("hostel") ||
                text.Contains("condo") || text.Contains("အိမ်လခ") || text.Contains("အခန်းခ"))
            {
                return CategoryType.Housing;
            }

            // 10. Health & Medical
            if (text.Contains("health") || text.Contains("medical") || text.Contains("medicine") ||
                text.Contains("doctor") || text.Contains("clinic") || text.Contains("hospital") ||
                text.Contains("pharmacy") || text.Contains("pill") || text.Contains("ဆေး") ||
                text.Contains("ဆေးခန်း") || text.Contains("ဆေးဖိုး"))
            {
                return CategoryType.Health;
            }

            return CategoryType.General;
        }

        /// <summary>
        /// Renders the complete category icon container with responsive pastel colors
        /// and smooth Lucide Animated micro-interactions.
        /// </summary>
        public static IHtmlContent RenderCategoryIcon(string? category, string? expenseName, string sizeClass = "h-12 w-12", string iconSizeClass = "h-6 w-6")
        {
            var type = DetectCategory(category, expenseName);
            string bgBorderColor;
            string svg;

            switch (type)
            {
                case CategoryType.Wifi:
                    bgBorderColor = "bg-blue-50 text-blue-600 border-blue-200/80 group-hover:bg-blue-100/70";
                    svg = $@"<svg class=""lucide lucide-wifi lucide-anim-wifi {iconSizeClass}"" xmlns=""http://www.w3.org/2000/svg"" viewBox=""0 0 24 24"" fill=""none"" stroke=""currentColor"" stroke-width=""2"" stroke-linecap=""round"" stroke-linejoin=""round"">
                                <path class=""wifi-arc-0"" d=""M2 8.82a15 15 0 0 1 20 0""/>
                                <path class=""wifi-arc-1"" d=""M5 12.859a10 10 0 0 1 14 0""/>
                                <path class=""wifi-arc-2"" d=""M8.5 16.429a5 5 0 0 1 7 0""/>
                                <path class=""wifi-arc-3"" d=""M12 20h.01""/>
                             </svg>";
                    break;

                case CategoryType.Transport:
                    bgBorderColor = "bg-sky-50 text-sky-600 border-sky-200/80 group-hover:bg-sky-100/70";
                    svg = $@"<svg class=""lucide lucide-bus lucide-anim-bus {iconSizeClass}"" xmlns=""http://www.w3.org/2000/svg"" viewBox=""0 0 24 24"" fill=""none"" stroke=""currentColor"" stroke-width=""2"" stroke-linecap=""round"" stroke-linejoin=""round"">
                                <path class=""bus-body"" d=""M8 6v6""/>
                                <path class=""bus-body"" d=""M15 6v6""/>
                                <path class=""bus-body"" d=""M2 12h19.6""/>
                                <path class=""bus-body"" d=""M18 18h3s.5-1.7.8-2.8c.1-.4.2-.8.2-1.2 0-.4-.1-.8-.2-1.2l-1.4-5C20.1 6.8 19.1 6 18 6H4a2 2 0 0 0-2 2v10h3""/>
                                <circle class=""bus-wheel"" cx=""7"" cy=""18"" r=""2""/>
                                <path class=""bus-body"" d=""M9 18h5""/>
                                <circle class=""bus-wheel"" cx=""16"" cy=""18"" r=""2""/>
                             </svg>";
                    break;

                case CategoryType.Groceries:
                    bgBorderColor = "bg-emerald-50 text-emerald-600 border-emerald-200/80 group-hover:bg-emerald-100/70";
                    svg = $@"<svg class=""lucide lucide-shopping-bag lucide-anim-bag {iconSizeClass}"" xmlns=""http://www.w3.org/2000/svg"" viewBox=""0 0 24 24"" fill=""none"" stroke=""currentColor"" stroke-width=""2"" stroke-linecap=""round"" stroke-linejoin=""round"">
                                <path class=""bag-body"" d=""M6 2 3 6v14a2 2 0 0 0 2 2h14a2 2 0 0 0 2-2V6l-3-4Z""/>
                                <path class=""bag-body"" d=""M3 6h18""/>
                                <path class=""bag-handle"" d=""M16 10a4 4 0 0 1-8 0""/>
                             </svg>";
                    break;

                case CategoryType.Drinks:
                    bgBorderColor = "bg-purple-50 text-purple-600 border-purple-200/80 group-hover:bg-purple-100/70";
                    svg = $@"<svg class=""lucide lucide-beer lucide-anim-beer {iconSizeClass}"" xmlns=""http://www.w3.org/2000/svg"" viewBox=""0 0 24 24"" fill=""none"" stroke=""currentColor"" stroke-width=""2"" stroke-linecap=""round"" stroke-linejoin=""round"">
                                <path d=""M17 11h1a3 3 0 0 1 0 6h-1""/>
                                <path d=""M9 12v6""/>
                                <path d=""M13 12v6""/>
                                <path d=""M14 7.5c-1 0-1.44.5-3 .5s-2-.5-3-.5-1.72.5-2.5.5a2.5 2.5 0 0 1 0-5c.78 0 1.57.5 2.5.5S9.44 3 11 3s2 .5 3 .5 1.72-.5 2.5-.5a2.5 2.5 0 0 1 0 5c-.78 0-1.5-.5-2.5-.5Z""/>
                                <path d=""M5 8v12a2 2 0 0 0 2 2h8a2 2 0 0 0 2-2V8""/>
                             </svg>";
                    break;

                case CategoryType.Coffee:
                    bgBorderColor = "bg-amber-50 text-amber-700 border-amber-200/80 group-hover:bg-amber-100/70";
                    svg = $@"<svg class=""lucide lucide-coffee lucide-anim-coffee {iconSizeClass}"" xmlns=""http://www.w3.org/2000/svg"" viewBox=""0 0 24 24"" fill=""none"" stroke=""currentColor"" stroke-width=""2"" stroke-linecap=""round"" stroke-linejoin=""round"">
                                <path d=""M10 2v2""/>
                                <path d=""M14 2v2""/>
                                <path d=""M16 8a1 1 0 0 1 1 1v8a4 4 0 0 1-4 4H7a4 4 0 0 1-4-4V9a1 1 0 0 1 1-1h12Z""/>
                                <path d=""M6 2v2""/>
                                <path d=""M17 10h1.5a2.5 2.5 0 0 1 0 5H17""/>
                             </svg>";
                    break;

                case CategoryType.Food:
                    bgBorderColor = "bg-orange-50 text-orange-600 border-orange-200/80 group-hover:bg-orange-100/70";
                    svg = $@"<svg class=""lucide lucide-utensils lucide-anim-utensils {iconSizeClass}"" xmlns=""http://www.w3.org/2000/svg"" viewBox=""0 0 24 24"" fill=""none"" stroke=""currentColor"" stroke-width=""2"" stroke-linecap=""round"" stroke-linejoin=""round"">
                                <path d=""M18 2v6a3 3 0 0 1-3 3 3 3 0 0 1-3-3V2""/>
                                <path d=""M15 2v12a2 2 0 0 1-2 2H9a2 2 0 0 1-2-2V2""/>
                                <path d=""M12 14v8""/>
                                <path d=""M7 2v20""/>
                                <path d=""M21 15V2v0a5 5 0 0 0-5 5v6c0 1.1.9 2 2 2h3Zm0 0v7""/>
                             </svg>";
                    break;

                case CategoryType.Utilities:
                    bgBorderColor = "bg-amber-50 text-amber-600 border-amber-200/80 group-hover:bg-amber-100/70";
                    svg = $@"<svg class=""lucide lucide-zap lucide-anim-zap {iconSizeClass}"" xmlns=""http://www.w3.org/2000/svg"" viewBox=""0 0 24 24"" fill=""none"" stroke=""currentColor"" stroke-width=""2"" stroke-linecap=""round"" stroke-linejoin=""round"">
                                <polygon points=""13 2 3 14 12 14 11 22 21 10 12 10 13 2""/>
                             </svg>";
                    break;

                case CategoryType.Entertainment:
                    bgBorderColor = "bg-pink-50 text-pink-600 border-pink-200/80 group-hover:bg-pink-100/70";
                    svg = $@"<svg class=""lucide lucide-ticket lucide-anim-ticket {iconSizeClass}"" xmlns=""http://www.w3.org/2000/svg"" viewBox=""0 0 24 24"" fill=""none"" stroke=""currentColor"" stroke-width=""2"" stroke-linecap=""round"" stroke-linejoin=""round"">
                                <path d=""M2 9a3 3 0 0 1 0 6v2a2 2 0 0 0 2 2h16a2 2 0 0 0 2-2v-2a3 3 0 0 1 0-6V7a2 2 0 0 0-2-2H4a2 2 0 0 0-2 2Z""/>
                                <path d=""M13 5v2""/>
                                <path d=""M13 17v2""/>
                                <path d=""M13 11v2""/>
                             </svg>";
                    break;

                case CategoryType.Housing:
                    bgBorderColor = "bg-indigo-50 text-indigo-600 border-indigo-200/80 group-hover:bg-indigo-100/70";
                    svg = $@"<svg class=""lucide lucide-home lucide-anim-icon {iconSizeClass}"" xmlns=""http://www.w3.org/2000/svg"" viewBox=""0 0 24 24"" fill=""none"" stroke=""currentColor"" stroke-width=""2"" stroke-linecap=""round"" stroke-linejoin=""round"">
                                <path d=""m3 9 9-7 9 7v11a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2z""/>
                                <polyline points=""9 22 9 12 15 12 15 22""/>
                             </svg>";
                    break;

                case CategoryType.Health:
                    bgBorderColor = "bg-rose-50 text-rose-600 border-rose-200/80 group-hover:bg-rose-100/70";
                    svg = $@"<svg class=""lucide lucide-heart-pulse lucide-anim-icon {iconSizeClass}"" xmlns=""http://www.w3.org/2000/svg"" viewBox=""0 0 24 24"" fill=""none"" stroke=""currentColor"" stroke-width=""2"" stroke-linecap=""round"" stroke-linejoin=""round"">
                                <path d=""M19 14c1.49-1.46 3-3.21 3-5.5A5.5 5.5 0 0 0 16.5 3c-1.76 0-3 .5-4.5 2-1.5-1.5-2.74-2-4.5-2A5.5 5.5 0 0 0 2 8.5c0 2.3 1.5 4.05 3 5.5l7 7Z""/>
                                <path d=""M3.22 12H9.5l.5-1 2 4.5 2-7 1.5 3.5h5.27""/>
                             </svg>";
                    break;

                case CategoryType.General:
                default:
                    bgBorderColor = "bg-slate-100 text-slate-600 border-slate-200/90 group-hover:bg-slate-200/70";
                    svg = $@"<svg class=""lucide lucide-receipt lucide-anim-receipt {iconSizeClass}"" xmlns=""http://www.w3.org/2000/svg"" viewBox=""0 0 24 24"" fill=""none"" stroke=""currentColor"" stroke-width=""2"" stroke-linecap=""round"" stroke-linejoin=""round"">
                                <path d=""M4 2v20l2-1 2 1 2-1 2 1 2-1 2 1 2-1 2 1V2l-2 1-2-1-2 1-2-1-2 1-2-1-2 1Z""/>
                                <path class=""receipt-line"" d=""M16 8h-8""/>
                                <path class=""receipt-line"" d=""M16 12h-8""/>
                                <path class=""receipt-line"" d=""M10 16H8""/>
                             </svg>";
                    break;
            }

            var html = $@"<div class=""flex {sizeClass} shrink-0 items-center justify-center rounded-2xl border shadow-xs transition-all duration-200 {bgBorderColor}"">{svg}</div>";
            return new HtmlString(html);
        }

        /// <summary>
        /// Action button icons with Lucide Animated micro-interactions
        /// </summary>
        public static IHtmlContent Eye(string extraClass = "h-3.5 w-3.5")
        {
            var svg = $@"<svg class=""lucide lucide-eye lucide-anim-eye {extraClass}"" xmlns=""http://www.w3.org/2000/svg"" viewBox=""0 0 24 24"" fill=""none"" stroke=""currentColor"" stroke-width=""2"" stroke-linecap=""round"" stroke-linejoin=""round"">
                            <path d=""M2 12s3-7 10-7 10 7 10 7-3 7-10 7-10-7-10-7Z""/>
                            <circle class=""eye-pupil"" cx=""12"" cy=""12"" r=""3""/>
                         </svg>";
            return new HtmlString(svg);
        }

        public static IHtmlContent Pencil(string extraClass = "h-3.5 w-3.5")
        {
            var svg = $@"<svg class=""lucide lucide-pencil lucide-anim-pencil {extraClass}"" xmlns=""http://www.w3.org/2000/svg"" viewBox=""0 0 24 24"" fill=""none"" stroke=""currentColor"" stroke-width=""2"" stroke-linecap=""round"" stroke-linejoin=""round"">
                            <path d=""M21.174 6.812a1 1 0 0 0-3.986-3.987L3.842 16.174a2 2 0 0 0-.5.83l-1.321 4.352a.5.5 0 0 0 .623.622l4.353-1.32a2 2 0 0 0 .83-.497z""/>
                            <path d=""m15 5 4 4""/>
                         </svg>";
            return new HtmlString(svg);
        }

        public static IHtmlContent Check(string extraClass = "h-3.5 w-3.5")
        {
            var svg = $@"<svg class=""lucide lucide-check-check lucide-anim-check {extraClass}"" xmlns=""http://www.w3.org/2000/svg"" viewBox=""0 0 24 24"" fill=""none"" stroke=""currentColor"" stroke-width=""2.5"" stroke-linecap=""round"" stroke-linejoin=""round"">
                            <path d=""M18 6 7 17l-5-5""/>
                            <path d=""m22 10-7.5 7.5L13 16""/>
                         </svg>";
            return new HtmlString(svg);
        }

        public static IHtmlContent Search(string extraClass = "h-4 w-4")
        {
            var svg = $@"<svg class=""lucide lucide-search lucide-anim-search {extraClass}"" xmlns=""http://www.w3.org/2000/svg"" viewBox=""0 0 24 24"" fill=""none"" stroke=""currentColor"" stroke-width=""2"" stroke-linecap=""round"" stroke-linejoin=""round"">
                            <circle cx=""11"" cy=""11"" r=""8""/>
                            <path d=""m21 21-4.3-4.3""/>
                         </svg>";
            return new HtmlString(svg);
        }

        public static IHtmlContent Trash(string extraClass = "h-4 w-4")
        {
            var svg = $@"<svg class=""lucide lucide-trash-2 lucide-anim-trash {extraClass}"" xmlns=""http://www.w3.org/2000/svg"" viewBox=""0 0 24 24"" fill=""none"" stroke=""currentColor"" stroke-width=""2"" stroke-linecap=""round"" stroke-linejoin=""round"">
                            <path class=""trash-lid"" d=""M3 6h18""/>
                            <path class=""trash-lid"" d=""M8 6V4a2 2 0 0 1 2-2h4a2 2 0 0 1 2 2v2""/>
                            <path d=""M19 6v14c0 1-1 2-2 2H7c-1 0-2-1-2-2V6""/>
                            <line x1=""10"" x2=""10"" y1=""11"" y2=""17""/>
                            <line x1=""14"" x2=""14"" y1=""11"" y2=""17""/>
                         </svg>";
            return new HtmlString(svg);
        }

        public static IHtmlContent ChipIcon(string categoryName, string extraClass = "h-4 w-4")
        {
            var cat = (categoryName ?? "").ToLowerInvariant();
            if (cat.Contains("food") || cat.Contains("dine"))
            {
                return new HtmlString($@"<svg class=""lucide lucide-utensils lucide-anim-utensils {extraClass}"" xmlns=""http://www.w3.org/2000/svg"" viewBox=""0 0 24 24"" fill=""none"" stroke=""currentColor"" stroke-width=""2"" stroke-linecap=""round"" stroke-linejoin=""round""><path d=""M18 2v6a3 3 0 0 1-3 3 3 3 0 0 1-3-3V2""/><path d=""M15 2v12a2 2 0 0 1-2 2H9a2 2 0 0 1-2-2V2""/><path d=""M12 14v8""/><path d=""M7 2v20""/><path d=""M21 15V2v0a5 5 0 0 0-5 5v6c0 1.1.9 2 2 2h3Zm0 0v7""/></svg>");
            }
            if (cat.Contains("transport") || cat.Contains("taxi") || cat.Contains("bus"))
            {
                return new HtmlString($@"<svg class=""lucide lucide-bus lucide-anim-bus {extraClass}"" xmlns=""http://www.w3.org/2000/svg"" viewBox=""0 0 24 24"" fill=""none"" stroke=""currentColor"" stroke-width=""2"" stroke-linecap=""round"" stroke-linejoin=""round""><path class=""bus-body"" d=""M8 6v6""/><path class=""bus-body"" d=""M15 6v6""/><path class=""bus-body"" d=""M2 12h19.6""/><path class=""bus-body"" d=""M18 18h3s.5-1.7.8-2.8c.1-.4.2-.8.2-1.2 0-.4-.1-.8-.2-1.2l-1.4-5C20.1 6.8 19.1 6 18 6H4a2 2 0 0 0-2 2v10h3""/><circle class=""bus-wheel"" cx=""7"" cy=""18"" r=""2""/><path class=""bus-body"" d=""M9 18h5""/><circle class=""bus-wheel"" cx=""16"" cy=""18"" r=""2""/></svg>");
            }
            if (cat.Contains("utility") || cat.Contains("utilities") || cat.Contains("wifi") || cat.Contains("bill"))
            {
                return new HtmlString($@"<svg class=""lucide lucide-zap lucide-anim-zap {extraClass}"" xmlns=""http://www.w3.org/2000/svg"" viewBox=""0 0 24 24"" fill=""none"" stroke=""currentColor"" stroke-width=""2"" stroke-linecap=""round"" stroke-linejoin=""round""><polygon points=""13 2 3 14 12 14 11 22 21 10 12 10 13 2""/></svg>");
            }
            if (cat.Contains("grocer") || cat.Contains("shop"))
            {
                return new HtmlString($@"<svg class=""lucide lucide-shopping-bag lucide-anim-bag {extraClass}"" xmlns=""http://www.w3.org/2000/svg"" viewBox=""0 0 24 24"" fill=""none"" stroke=""currentColor"" stroke-width=""2"" stroke-linecap=""round"" stroke-linejoin=""round""><path class=""bag-body"" d=""M6 2 3 6v14a2 2 0 0 0 2 2h14a2 2 0 0 0 2-2V6l-3-4Z""/><path class=""bag-body"" d=""M3 6h18""/><path class=""bag-handle"" d=""M16 10a4 4 0 0 1-8 0""/></svg>");
            }
            if (cat.Contains("entertainment") || cat.Contains("ticket"))
            {
                return new HtmlString($@"<svg class=""lucide lucide-ticket lucide-anim-ticket {extraClass}"" xmlns=""http://www.w3.org/2000/svg"" viewBox=""0 0 24 24"" fill=""none"" stroke=""currentColor"" stroke-width=""2"" stroke-linecap=""round"" stroke-linejoin=""round""><path d=""M2 9a3 3 0 0 1 0 6v2a2 2 0 0 0 2 2h16a2 2 0 0 0 2-2v-2a3 3 0 0 1 0-6V7a2 2 0 0 0-2-2H4a2 2 0 0 0-2 2Z""/><path d=""M13 5v2""/><path d=""M13 17v2""/><path d=""M13 11v2""/></svg>");
            }

            return new HtmlString($@"<svg class=""lucide lucide-receipt lucide-anim-receipt {extraClass}"" xmlns=""http://www.w3.org/2000/svg"" viewBox=""0 0 24 24"" fill=""none"" stroke=""currentColor"" stroke-width=""2"" stroke-linecap=""round"" stroke-linejoin=""round""><path d=""M4 2v20l2-1 2 1 2-1 2 1 2-1 2 1 2-1 2 1V2l-2 1-2-1-2 1-2-1-2 1-2-1-2 1Z""/><path class=""receipt-line"" d=""M16 8h-8""/><path class=""receipt-line"" d=""M16 12h-8""/><path class=""receipt-line"" d=""M10 16H8""/></svg>");
        }

        public static IHtmlContent Gift(string extraClass = "h-4 w-4")
        {
            var svg = $@"<svg class=""lucide lucide-gift {extraClass}"" xmlns=""http://www.w3.org/2000/svg"" viewBox=""0 0 24 24"" fill=""none"" stroke=""currentColor"" stroke-width=""2"" stroke-linecap=""round"" stroke-linejoin=""round"">
                            <polyline points=""20 12 20 22 4 22 4 12""/>
                            <rect width=""20"" height=""5"" x=""2"" y=""7""/>
                            <line x1=""12"" x2=""12"" y1=""22"" y2=""7""/>
                            <path d=""M12 7H7.5a2.5 2.5 0 0 1 0-5C11 2 12 7 12 7z""/>
                            <path d=""M12 7h4.5a2.5 2.5 0 0 0 0-5C13 2 12 7 12 7z""/>
                         </svg>";
            return new HtmlString(svg);
        }
    }
}

