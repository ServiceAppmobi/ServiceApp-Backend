using Newtonsoft.Json;
using RoyalApps.Areas.api.Models.ResponseModel;
using RoyalApps.Areas.API.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Web;

namespace RoyalApps.Helpers
{
    public static class JsonHelper<T>
    {
        /// <summary>
        /// Przygotowanie response dla API na podstawie przekazanego modelu
        /// </summary>
        /// <param name="model">model</param>
        /// <returns></returns>
        public static HttpResponseMessage CreateResponse(T model)
        {
            try
            {
                var json = JsonConvert.SerializeObject(model);
                var response = new HttpResponseMessage()
                {
                    Content = new StringContent(json)
                };

                response.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");

                return response;

            }
            catch (Exception)
            {

                throw;
            }
        }
    }
}