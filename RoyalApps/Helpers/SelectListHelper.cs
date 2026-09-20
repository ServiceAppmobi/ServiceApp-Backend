using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;
using System.Web.Mvc;
using System.Web.WebPages.Html;

namespace RoyalApps.Helpers
{
    public static class SelectListHelper
    {
        public static SelectList ToSelectList<T>(this IEnumerable<T> itemsToMap, Func<T, string> textProperty, Func<T, string> valueProperty, Predicate<T> isSelected)
        {
            var result = new List<System.Web.WebPages.Html.SelectListItem>();

            foreach (var item in itemsToMap)
            {
                result.Add(new System.Web.WebPages.Html.SelectListItem
                {
                    Value = valueProperty(item),
                    Text = textProperty(item),
                    Selected = isSelected != null ? isSelected(item) : false
                });
            }
            return new SelectList(result);
        }
    }
}