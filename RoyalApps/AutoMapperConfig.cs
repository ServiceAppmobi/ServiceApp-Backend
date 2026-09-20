using AutoMapper;
using RoyalApps.Areas.api.Models.AccountModel;
using RoyalApps.Areas.api.Models.RegisterModel;
using RoyalApps.Areas.api.Models.ServiceModel;

namespace RoyalApps
{
    /// <summary>
    /// AutoMapperConfig
    /// </summary>
    public static class AutoMapperConfig
    {
        /// <summary>
        /// Register mappings
        /// </summary>
        public static void RegisterMappings()
        {
            Mapper.Initialize(cfg => {
                cfg.CreateMap<ServiceOrderToTranslate, ServiceOrderPending>();
                cfg.CreateMap<ServiceOrderToTranslate, ServiceOrderAccepted>();
                cfg.CreateMap<ServiceOrderToTranslate, ServiceOrderCompleatedToRating>();
                cfg.CreateMap<ServiceOrderToTranslate, ProviderServiceModel>();
                cfg.CreateMap<ServiceOrderToTranslate, ProviderServiceModelExt>();
                cfg.CreateMap<ServiceOrderToTranslate, ProviderAcceptedOrderDetails>();
                cfg.CreateMap<ServiceOrderToTranslate, ProviderPendingOrderDetails>();
                cfg.CreateMap<ServiceIdModel, GroupServiceModel>()
                    .ForMember(dest => dest.serviceGroupId, opts => opts.MapFrom(src => src.serviceId));
                cfg.CreateMap<GroupServiceModel, ServiceIdModel>()
                    .ForMember(dest => dest.serviceId, opts => opts.MapFrom(src => src.serviceGroupId));
                cfg.CreateMap<UserProfileExtend, UserProfile>();
                cfg.CreateMap<UserProfileExtend, UserProfileWithToken>();
                cfg.CreateMap<ServiceOrderToTranslate, ProviderServiceModelDetails>();
            });
        }
    }
}