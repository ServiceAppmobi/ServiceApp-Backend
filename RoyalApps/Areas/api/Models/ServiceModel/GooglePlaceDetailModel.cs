using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;

namespace RoyalApps.Areas.api.Models.ServiceModel
{
    public class GooglePlaceDetailModel
    {
        [JsonProperty("html_attributions")]
        public object[] HtmlAttributions { get; set; }

        [JsonProperty("result")]
        public GooglePlaceDetailResultModel Result { get; set; }

        [JsonProperty("status")]
        public string Status { get; set; }
    }

    public class GooglePlaceDetailResultModel
    {
        [JsonProperty("address_components")]
        public GooglePlaceDetailAddressComponentModel[] AddressComponents { get; set; }

        [JsonProperty("adr_address")]
        public string AdrAddress { get; set; }

        [JsonProperty("formatted_address")]
        public string FormattedAddress { get; set; }

        [JsonProperty("formatted_phone_number")]
        public string FormattedPhoneNumber { get; set; }

        [JsonProperty("geometry")]
        public GooglePlaceDetailGeometryModel Geometry { get; set; }

        [JsonProperty("icon")]
        public Uri Icon { get; set; }

        [JsonProperty("id")]
        public string Id { get; set; }

        [JsonProperty("international_phone_number")]
        public string InternationalPhoneNumber { get; set; }

        [JsonProperty("name")]
        public string Name { get; set; }

        [JsonProperty("opening_hours")]
        public GooglePlaceDetailOpeningHoursModel OpeningHours { get; set; }

        [JsonProperty("photos")]
        public GooglePlaceDetailPhotoModel[] Photos { get; set; }

        [JsonProperty("place_id")]
        public string PlaceId { get; set; }

        [JsonProperty("plus_code")]
        public GooglePlaceDetailPlusCodeModel PlusCode { get; set; }

        [JsonProperty("rating")]
        public long Rating { get; set; }

        [JsonProperty("reference")]
        public string Reference { get; set; }

        [JsonProperty("reviews")]
        public GooglePlaceDetailReviewModel[] Reviews { get; set; }

        [JsonProperty("scope")]
        public string Scope { get; set; }

        [JsonProperty("types")]
        public string[] Types { get; set; }

        [JsonProperty("url")]
        public Uri Url { get; set; }

        [JsonProperty("user_ratings_total")]
        public long UserRatingsTotal { get; set; }

        [JsonProperty("utc_offset")]
        public long UtcOffset { get; set; }

        [JsonProperty("vicinity")]
        public string Vicinity { get; set; }

        [JsonProperty("website")]
        public Uri Website { get; set; }
    }

    public class GooglePlaceDetailAddressComponentModel
    {
        [JsonProperty("long_name")]
        public string LongName { get; set; }

        [JsonProperty("short_name")]
        public string ShortName { get; set; }

        [JsonProperty("types")]
        public string[] Types { get; set; }
    }

    public class GooglePlaceDetailGeometryModel
    {
        [JsonProperty("location")]
        public GooglePlaceDetailLocationModel Location { get; set; }

        [JsonProperty("viewport")]
        public GooglePlaceDetailViewportModel Viewport { get; set; }
    }

    public class GooglePlaceDetailLocationModel
    {
        [JsonProperty("lat")]
        public double Lat { get; set; }

        [JsonProperty("lng")]
        public double Lng { get; set; }
    }

    public class GooglePlaceDetailViewportModel
    {
        [JsonProperty("northeast")]
        public GooglePlaceDetailLocationModel Northeast { get; set; }

        [JsonProperty("southwest")]
        public GooglePlaceDetailLocationModel Southwest { get; set; }
    }

    public class GooglePlaceDetailOpeningHoursModel
    {
        [JsonProperty("open_now")]
        public bool OpenNow { get; set; }

        [JsonProperty("periods")]
        public GooglePlaceDetailPeriodModel[] Periods { get; set; }

        [JsonProperty("weekday_text")]
        public string[] WeekdayText { get; set; }
    }

    public class GooglePlaceDetailPeriodModel
    {
        [JsonProperty("close")]
        public GooglePlaceDetailOpenCloseModel Close { get; set; }

        [JsonProperty("open")]
        public GooglePlaceDetailOpenCloseModel Open { get; set; }
    }

    public class GooglePlaceDetailOpenCloseModel
    {
        [JsonProperty("day")]
        public long Day { get; set; }

        [JsonProperty("time")]
        public string Time { get; set; }
    }

    public class GooglePlaceDetailPhotoModel
    {
        [JsonProperty("height")]
        public long Height { get; set; }

        [JsonProperty("html_attributions")]
        public string[] HtmlAttributions { get; set; }

        [JsonProperty("photo_reference")]
        public string PhotoReference { get; set; }

        [JsonProperty("width")]
        public long Width { get; set; }
    }

    public class GooglePlaceDetailPlusCodeModel
    {
        [JsonProperty("compound_code")]
        public string CompoundCode { get; set; }

        [JsonProperty("global_code")]
        public string GlobalCode { get; set; }
    }

    public class GooglePlaceDetailReviewModel
    {
        [JsonProperty("author_name")]
        public string AuthorName { get; set; }

        [JsonProperty("author_url")]
        public Uri AuthorUrl { get; set; }

        [JsonProperty("language")]
        public string Language { get; set; }

        [JsonProperty("profile_photo_url")]
        public Uri ProfilePhotoUrl { get; set; }

        [JsonProperty("rating")]
        public long Rating { get; set; }

        [JsonProperty("relative_time_description")]
        public string RelativeTimeDescription { get; set; }

        [JsonProperty("text")]
        public string Text { get; set; }

        [JsonProperty("time")]
        public long Time { get; set; }
    }
}