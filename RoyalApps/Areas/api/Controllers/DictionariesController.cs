using RoyalApps.Areas.API.Models;
using RoyalApps.Areas.API.Repostories;
using System.Collections.Generic;
using System.Linq;
using System.Web.Http;
using RoyalApps.Helpers;
using RoyalApps.Repostories;
using RoyalApps.Areas.api.Models.ServiceModel;
using System.Net;
using RoyalApps.Areas.api.Filters;
using Swashbuckle.Swagger.Annotations;
using RoyalApps.Areas.api.Models.CreditCardModel;
using NLog;
using RoyalApps.Model;
using System;
using RoyalApps.Areas.api.Repositories.INotificationsRepository;

namespace RoyalApps.Areas.API
{
    /// <summary>
    /// DictionariesController
    /// </summary>
    public class DictionariesController : ApiControllerBase
    {
        private static Logger logger = LogManager.GetCurrentClassLogger();
        private readonly IHomeApiRepository homeApiRepository;
        private readonly IRegisterApiRepository registerApiRepository;
        private readonly IAccountRepository accountRepository;

        /// <summary>
        /// Parameterized constructor
        /// </summary>
        /// <param name="homeApiRepository"></param>
        /// <param name="homeRepository"></param>
        /// <param name="registerApiRepository"></param>
        public DictionariesController(IHomeApiRepository homeApiRepository, IHomeRepository homeRepository,
            IRegisterApiRepository registerApiRepository, IAccountRepository accountRepository) : base(homeRepository)
        {
            this.homeApiRepository = homeApiRepository;
            this.registerApiRepository = registerApiRepository;
            this.accountRepository = accountRepository;
        }

        /// <summary>
        /// Pobierz listę Państw wraz kodem kierunkowym
        /// </summary>
        /// <returns></returns>
        [HttpGet]
        [Multilanguage]
        [SwaggerResponse(HttpStatusCode.OK, null, typeof(List<CountryModel>))]
        [SwaggerResponse(HttpStatusCode.BadRequest, null, typeof(ErrorMessage))]
        public IHttpActionResult GetCountries()
        {
            var result = registerApiRepository.GetCountries();

            //Check if the request done by registered user, put country,
            //his telephone registered in, to the first place
            if(UserId.Length > 0)
            {
                // Find all information about user
                Aspnetuserdetails userDetail = homeApiRepository.LoggedUserDetails(UserId);
                var resultExtend = accountRepository.GetUserData(new Guid(userDetail.useridcrm), Culture);
                if(resultExtend.CountryId != null)
                {
                    // Change possition of country
                    var oldIndex = result.FindIndex(x => x.id.ToString() == resultExtend.CountryId);
                    var defaultCountry = result[oldIndex];
                    result.RemoveAt(oldIndex);
                    result.Insert(0, defaultCountry);
                }
            }

            TranslateHelper.TanslateCountries(result, Culture.Name);
            logger.Trace("Dictionaries API Language: " + Culture != null ? Culture.DisplayName : "N/A");
            return Ok(result);
        }

        /// <summary>
        /// Pobranie całej listy typu świadczonych usług 
        /// </summary>
        /// <returns></returns>
        [HttpGet]
        [Multilanguage]
        [SwaggerResponse(HttpStatusCode.OK, null, typeof(List<ServiceIdModel>))]
        [SwaggerResponse(HttpStatusCode.BadRequest, null, typeof(ErrorMessage))]
        public IHttpActionResult GetAllTypesServices()
        {
            List<ServiceIdModel> result = registerApiRepository.GetAllTypesServices(Culture);
            return Ok(result);
        }

        /// <summary>
        /// Get failure subjects
        /// </summary>
        /// <returns></returns>
        [HttpGet]
        [Multilanguage]
        [SwaggerResponse(HttpStatusCode.OK, null, typeof(List<FailureSubject>))]
        [SwaggerResponse(HttpStatusCode.BadRequest, null, typeof(ErrorMessage))]
        public IHttpActionResult GetFailureSubjects()
        {
            var result = homeApiRepository.GetFailureSubjects(Culture);
            return Ok(result);
        }

        /// <summary>
        /// Pobranie wartości odległości świadczonych usług
        /// </summary>
        /// <returns></returns>
        [HttpGet]
        [Multilanguage]
        [SwaggerResponse(HttpStatusCode.OK, null, typeof(List<DistanceAreaModel>))]
        [SwaggerResponse(HttpStatusCode.BadRequest, null, typeof(ErrorMessage))]
        public IHttpActionResult GetDistanceArea()
        {
            var result = homeApiRepository.RetrieveOptionSet("account", "new_obszardzialalnosci");
            var resultList = result.Options.ToList();

            List<DistanceAreaModel> listDistance = new List<DistanceAreaModel>();
            foreach (var item in resultList)
            {
                DistanceAreaModel distanceModel = new DistanceAreaModel()
                {
                    id = item.Value,
                    value = item.Label.LocalizedLabels[0].Label
                };

                listDistance.Add(distanceModel);
            }

            return Ok(listDistance);
        }

        /// <summary>
        /// Pobranie typu konta
        /// </summary>
        /// <returns></returns>
        [HttpGet]
        [Multilanguage]
        [SwaggerResponse(HttpStatusCode.OK, null, typeof(List<AccountTypeModel>))]
        [SwaggerResponse(HttpStatusCode.BadRequest, null, typeof(ErrorMessage))]
        public IHttpActionResult GetAccountType()
        {
            var result = homeApiRepository.RetrieveOptionSet("contact", "new_stanowisko");
            var resultList = result.Options.ToList();

            List<AccountTypeModel> accountTypeList = new List<AccountTypeModel>();
            foreach (var item in resultList.Where(x => x.Value == 100000009 || x.Value == 100000006))
            {
                AccountTypeModel accountTypeModel = new AccountTypeModel()
                {
                    id = item.Value,
                    name = item.Label.LocalizedLabels[0].Label
                };

                accountTypeList.Add(accountTypeModel);
            }

            TranslateHelper.TanslateAccountType(accountTypeList, Culture.Name);

            return Ok(accountTypeList);
        }

        /// <summary>
        /// Get credit cards types
        /// </summary>
        /// <returns></returns>
        [HttpGet]
        [Multilanguage]
        [SwaggerResponse(HttpStatusCode.OK, null, typeof(List<AccountTypeModel>))]
        [SwaggerResponse(HttpStatusCode.BadRequest, null, typeof(ErrorMessage))]
        public IHttpActionResult CreditCardType()
        {
            var result = homeApiRepository.RetrieveOptionSet("po_creditcard", "po_type")
                .Options.Select(x => new CreditCardType { Name = x.Label.LocalizedLabels[0].Label, Id = x.Value.Value } ).ToList();

            return Ok(result);
        }
    }
}