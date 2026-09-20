using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;

namespace RoyalApps.Areas.api.Models.ServiceModel
{
    public class GoogleNearByResponseModel
    {
        [JsonProperty("html_attributions")]
        public object[] HtmlAttributions { get; set; }

        [JsonProperty("next_page_token")]
        public string NextPageToken { get; set; }

        [JsonProperty("results")]
        public GoogleNearByResultModel[] Results { get; set; }

        [JsonProperty("status")]
        public string Status { get; set; }
    }
    public partial class GoogleNearByResultModel
    {
        [JsonProperty("geometry")]
        public GoogleNearByGeometryModel Geometry { get; set; }

        [JsonProperty("icon")]
        public Uri Icon { get; set; }

        [JsonProperty("id")]
        public string Id { get; set; }

        [JsonProperty("name")]
        public string Name { get; set; }

        [JsonProperty("opening_hours")]
        public GoogleNearByOpeningHoursModel OpeningHours { get; set; }

        [JsonProperty("photos", NullValueHandling = NullValueHandling.Ignore)]
        public GoogleNearByPhotoModel[] Photos { get; set; }

        [JsonProperty("place_id")]
        public string PlaceId { get; set; }

        [JsonProperty("plus_code", NullValueHandling = NullValueHandling.Ignore)]
        public GoogleNearByPlusCodeModel PlusCode { get; set; }

        [JsonProperty("rating")]
        public double Rating { get; set; }

        [JsonProperty("reference")]
        public string Reference { get; set; }

        [JsonProperty("scope")]
        public string Scope { get; set; }

        [JsonProperty("types")]
        public string[] Types { get; set; }

        [JsonProperty("user_ratings_total")]
        public long UserRatingsTotal { get; set; }

        [JsonProperty("vicinity")]
        public string Vicinity { get; set; }
    }
    public partial class GoogleNearByGeometryModel
    {
        [JsonProperty("location")]
        public GoogleNearByLocationModel Location { get; set; }

        [JsonProperty("viewport")]
        public GoogleNearByViewportModel Viewport { get; set; }
    }

    public partial class GoogleNearByLocationModel
    {
        [JsonProperty("lat")]
        public double Lat { get; set; }

        [JsonProperty("lng")]
        public double Lng { get; set; }
    }

    public partial class GoogleNearByViewportModel
    {
        [JsonProperty("northeast")]
        public GoogleNearByLocationModel Northeast { get; set; }

        [JsonProperty("southwest")]
        public GoogleNearByLocationModel Southwest { get; set; }
    }

    public partial class GoogleNearByOpeningHoursModel
    {
        [JsonProperty("open_now")]
        public bool OpenNow { get; set; }
    }

    public partial class GoogleNearByPhotoModel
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

    public partial class GoogleNearByPlusCodeModel
    {
        [JsonProperty("compound_code")]
        public string CompoundCode { get; set; }

        [JsonProperty("global_code")]
        public string GlobalCode { get; set; }
    }
   

}