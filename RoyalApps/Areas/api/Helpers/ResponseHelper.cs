using RoyalApps.Areas.api.Models.ResponseModel;
using RoyalApps.Areas.API.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;
using System.Web.Http.Results;

namespace RoyalApps.Areas.api.Helpers
{
    public class ResponseHelper
    {
        /// <summary>
        /// Przygotowanie modelu z odpowiedzią 
        /// </summary>
        /// <param name="status">status wiadomośći ERROR/OK</param>
        /// <param name="code">kod błędu</param>
        /// <param name="message">wiadomość</param>
        /// <param name="data">zbiór danych</param>
        /// <returns>ResponseModel</returns>
        public static ResponseModel CreateResponseModel(string status = null, string code = null, string message = null, object data = null)
        {
            try
            {
                ResponseModel response = new ResponseModel();
                response.status = status;
                response.code = code;
                response.message = message;
                response.data = data;

                return response;

            }
            catch (Exception)
            {

                throw;
            }
        }
    }
}