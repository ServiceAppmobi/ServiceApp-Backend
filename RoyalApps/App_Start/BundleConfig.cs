using System;
using System.Collections.Generic;
using System.Linq;
using System.Web.Optimization;

namespace RoyalApps
{
    public class BundleConfig
    {
        // For more information on bundling, visit http://go.microsoft.com/fwlink/?LinkId=301862
        public static void RegisterBundles(BundleCollection bundles)
        {
            #region strona logowania

            bundles.Add(new StyleBundle("~/bundles/panel-style").Include(
                    "~/Content/themes/izarzadca/css/style.default.css",
                    "~/Content/themes/izarzadca/css/jquery.datatables.css"
                ));

            #endregion

            #region strona logowania

            bundles.Add(new StyleBundle("~/bundles/panel-popup").Include(
                    "~/Content/themes/izarzadca/css/style.default.popup.css"
                ));

            #endregion

            #region strona po zalogowaniu

            bundles.Add(new StyleBundle("~/bundles/panel-login-style").Include(
                    "~/Content/themes/izarzadca/css/front/main.css",
                    "~/Content/themes/izarzadca/css/front/front.css"
                ));

            #endregion

            #region kalendarz

            bundles.Add(new ScriptBundle("~/bundles/calendar").Include(
                "~/Content/themes/izarzadca/js/libs/DayPilotLiteMvc-1.5.414/daypilot-all.min.js"
                ));

            #endregion

            #region jquery-only

            bundles.Add(new ScriptBundle("~/bundles/start-scripts").Include(
                     "~/Content/themes/izarzadca/js/jquery-1.9.1.js",
                     "~/Content/themes/izarzadca/js/jquery-ui-1.10.3.min.js",
                     "~/Content/themes/izarzadca/js/jquery-migrate-1.2.1.min.js",
                     "~/Content/themes/izarzadca/js/bootstrap.min.js",
                     "~/Content/themes/izarzadca/js/custom.js",
                     "~/Content/themes/izarzadca/js/common.js"                     
            ));

            #endregion

            #region strona główna - dashboard

            bundles.Add(new ScriptBundle("~/bundles/home-scripts").Include(
                     "~/Content/themes/izarzadca/js/modernizr.min.js",
                     "~/Content/themes/izarzadca/js/jquery.sparkline.min.js",
                     "~/Content/themes/izarzadca/js/toggles.min.js",
                     "~/Content/themes/izarzadca/js/retina.min.js",
                     "~/Content/themes/izarzadca/js/jquery.cookies.js",
                     "~/Content/themes/izarzadca/js/flot/jquery.flot.min.js",
                     "~/Content/themes/izarzadca/js/flot/jquery.flot.resize.min.js",
                     "~/Content/themes/izarzadca/js/flot/jquery.flot.spline.min.js",
                     "~/Content/themes/izarzadca/js/morris.min.js",
                     "~/Content/themes/izarzadca/js/raphael-2.1.0.min.js",
                     "~/Content/themes/izarzadca/js/dashboard.js"
            ));

            #endregion

            #region formularze

            bundles.Add(new ScriptBundle("~/bundles/form-scripts").Include(
                     "~/Content/themes/izarzadca/js/modernizr.min.js",
                     "~/Content/themes/izarzadca/js/jquery.sparkline.min.js",
                     "~/Content/themes/izarzadca/js/toggles.min.js",
                     "~/Content/themes/izarzadca/js/retina.min.js",
                     "~/Content/themes/izarzadca/js/jquery.cookies.js",

                     "~/Content/themes/izarzadca/js/jquery.autogrow-textarea.js",
                     "~/Content/themes/izarzadca/js/bootstrap-timepicker.min.js",
                     "~/Content/themes/izarzadca/js/jquery.maskedinput.min.js",
                     "~/Content/themes/izarzadca/js/jquery.tagsinput.min.js",
                     "~/Content/themes/izarzadca/js/jquery.mousewheel.js",
                     "~/Content/themes/izarzadca/js/select2.min.js",
                     "~/Content/themes/izarzadca/js/dropzone.min.js",
                     "~/Content/themes/izarzadca/js/colorpicker.js"                   
            ));

            #endregion

            #region tabele

                bundles.Add(new ScriptBundle("~/bundles/table-scripts").Include(
                         "~/Content/themes/izarzadca/js/modernizr.min.js",
                         "~/Content/themes/izarzadca/js/jquery.sparkline.min.js",
                         "~/Content/themes/izarzadca/js/toggles.min.js",
                         "~/Content/themes/izarzadca/js/retina.min.js",
                         "~/Content/themes/izarzadca/js/jquery.cookies.js",
                         "~/Content/themes/izarzadca/js/jquery.datatables.min.js",
                         "~/Content/themes/izarzadca/js/select2.min.js"
                )); 
           
            #endregion
            
            #region Highcharts

            bundles.Add(new ScriptBundle("~/bundles/highchart-scripts").Include(
                "~/Content/themes/izarzadca/js/Highcharts-3.0.1/js/highcharts.src.js"
            ));

            #endregion

            #region kalendarz

            bundles.Add(new StyleBundle("~/bundles/calendar-style").Include(
                    "~/Content/themes/izarzadca/css/calendar/calendar_blue.css",
                    "~/Content/themes/izarzadca/css/calendar/calendar_g.css",
                    "~/Content/themes/izarzadca/css/calendar/calendar_green.css",
                    "~/Content/themes/izarzadca/css/calendar/calendar_traditional.css",
                    "~/Content/themes/izarzadca/css/calendar/calendar_transparent.css",
                    "~/Content/themes/izarzadca/css/calendar/calendar_white.css",
                    "~/Content/themes/izarzadca/css/calendar/month_blue.css",
                    "~/Content/themes/izarzadca/css/calendar/month_g.css",
                    "~/Content/themes/izarzadca/css/calendar/month_green.css",
                    "~/Content/themes/izarzadca/css/calendarmonth_traditional.css",
                    "~/Content/themes/izarzadca/css/calendar/month_transparent.css",
                    "~/Content/themes/izarzadca/css/calendar/month_white.css",
                    "~/Content/themes/izarzadca/css/calendar/navigator_green.css",
                    "~/Content/themes/izarzadca/css/calendar/navigator_transparent.css",
                    "~/Content/themes/izarzadca/css/calendar/navigator_white.css"
                ));

            #endregion

            #region colorpiker

            bundles.Add(new StyleBundle("~/bundles/colorpiker-style").Include(
                    "~/Content/themes/izarzadca/css/colorpicker.css"
                ));

            #endregion

            BundleTable.EnableOptimizations = true;
        }
    }
}
