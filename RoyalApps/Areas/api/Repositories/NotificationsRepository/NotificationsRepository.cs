using System;
using Xrm;
using Microsoft.Xrm.Client;
using Microsoft.Xrm.Client.Services;
using RoyalApps.Areas.API.Models;
using System.Globalization;
using RoyalApps.Areas.api.Models.NotificationsModel;
using System.Linq;
using Microsoft.Xrm.Sdk;
using System.Collections.Generic;
using RoyalApps.Areas.api.Consts;
using Microsoft.Xrm.Tooling.Connector;

namespace RoyalApps.Areas.api.Repositories.INotificationsRepository
{
    /// <summary>
    /// NotificationsRepository
    /// </summary>
    public class NotificationsRepository : BaseRepository, INotificationsRepository
    {
        /// <summary>
        /// Register or update device registration
        /// </summary>
        /// <param name="deviceRegistration"></param>
        /// <param name="contactId"></param>
        /// <param name="culture"></param>
        /// <returns></returns>
        public BaseOperationResult RegisterOrUpdateDevice(DeviceRegistration deviceRegistration, Guid contactId, CultureInfo culture)
        {
            CrmServiceClient connection = Connection;
            using (OrganizationService proxy = new OrganizationService(connection))
            {
                XrmServiceContext svcContext = new XrmServiceContext(proxy);

                if (deviceRegistration.IsActive)
                {
                    var existingDevice = svcContext.new_urzadzeniaSet.FirstOrDefault(x =>
                            x.new_Kontakt.Id == contactId
                            && x.new_Handle == deviceRegistration.Handle);

                    if (existingDevice != null)
                    {
                        if (existingDevice.statuscode.Value == (int)StatusCode.Active)
                            return new BaseOperationResult(true);

                        existingDevice.statuscode = new OptionSetValue((int)StatusCode.Active);
                        svcContext.UpdateObject(existingDevice);
                        svcContext.SaveChanges();
                    }
                    else
                    {
                        var registration = new new_urzadzenia
                        {
                            new_Kontakt = new EntityReference(Contact.EntityLogicalName, contactId),
                            new_Idurzadzenia = deviceRegistration.DeviceId,
                            new_Systemoperacyjny = new OptionSetValue((int)deviceRegistration.Platform),
                            new_Handle = deviceRegistration.Handle,
                            statuscode = new OptionSetValue((int)StatusCode.Active)
                        };
                        svcContext.AddObject(registration);
                        svcContext.SaveChanges();
                    }
                }
                else
                {
                    var deactivatedDevice = svcContext.new_urzadzeniaSet.FirstOrDefault(x =>
                        x.new_Kontakt.Id == contactId
                        && x.new_Handle == deviceRegistration.Handle
                        && x.statuscode.Value == (int)StatusCode.Active);
                    if (deactivatedDevice != null)
                    {
                        deactivatedDevice.statuscode = new OptionSetValue((int)StatusCode.Inactive);
                        svcContext.UpdateObject(deactivatedDevice);
                        svcContext.SaveChanges();
                    }
                }
                return new BaseOperationResult(true);
            }
        }

        /// <summary>
        /// Delete device registration
        /// </summary>
        /// <param name="deviceId"></param>
        /// <param name="contactId"></param>
        /// <param name="culture"></param>
        /// <returns></returns>
        public BaseOperationResult DeleteDevice(string deviceId, Guid contactId, CultureInfo culture)
        {
            CrmServiceClient connection = Connection;
            using (OrganizationService proxy = new OrganizationService(connection))
            {
                XrmServiceContext svcContext = new XrmServiceContext(proxy);

                var registration = svcContext.CreateQuery<new_urzadzenia>()
                    .Where(x => x.new_Kontakt.Id == contactId 
                    && x.new_Idurzadzenia == deviceId 
                    && x.statuscode.Value == (int)StatusCode.Active).FirstOrDefault();

                if (registration == null)
                {
                    return new BaseOperationResult(false,
                        new ErrorMessage
                        {
                            Code = CommonConsts.E279,
                            Message = errorCodeResources.GetString($"E{CommonConsts.E279}", culture)
                        });
                }

                registration.statuscode = new OptionSetValue((int)StatusCode.Inactive);
                svcContext.UpdateObject(registration);
                svcContext.SaveChanges();

            }

            return new BaseOperationResult(true);
        }

        /// <summary>
        /// Get user device registrations
        /// </summary>
        /// <param name="contactId"></param>
        /// <returns></returns>
        public List<DeviceRegistration> GetUserDeviceRegistrations(Guid contactId)
        {
            CrmServiceClient connection = Connection;
            using (OrganizationService proxy = new OrganizationService(connection))
            {
                XrmServiceContext svcContext = new XrmServiceContext(proxy);

                var devices = svcContext.CreateQuery<new_urzadzenia>().Where(
                x => x.new_Kontakt.Id == contactId
                && x.statuscode.Value == (int)StatusCode.Active
                ).Select(x => new
                {
                    x.new_Handle,
                    x.new_Idurzadzenia,
                    x.new_Systemoperacyjny
                }).ToList();

                List<DeviceRegistration> deviceRegistrations = new List<DeviceRegistration>();

                foreach (var item in devices)
                {
                    deviceRegistrations.Add(
                        new DeviceRegistration
                        {
                            DeviceId = item.new_Idurzadzenia,
                            Handle = item.new_Handle,
                            Platform = (DevicePlatform)item.new_Systemoperacyjny.Value
                        });
                }

                return deviceRegistrations;
            }
        }

        /// <summary>
        /// Get user device registrations for service order
        /// </summary>
        /// <param name="serviceId"></param>
        /// <returns></returns>
        public List<DeviceRegistration> GetUserDeviceRegistrationsForServiceOrder(Guid serviceId)
        {
            CrmServiceClient connection = Connection;
            using (OrganizationService proxy = new OrganizationService(connection))
            {
                XrmServiceContext svcContext = new XrmServiceContext(proxy);


                var devices = (from orderInfo in svcContext.CreateQuery<new_z>()
                                join accountInfo in svcContext.CreateQuery<Account>()
                                on orderInfo.new_Informacjawysanado.Id equals accountInfo.Id
                                join deviceInfo in svcContext.CreateQuery<new_urzadzenia>()
                                on accountInfo.PrimaryContactId.Id equals deviceInfo.new_Kontakt.Id
                                where orderInfo.new_InformacjawysanadofirmId.Id == serviceId
                                && deviceInfo.statuscode.Value == (int)StatusCode.Active
                                select new
                                {
                                    deviceInfo.new_Handle,
                                    deviceInfo.new_Idurzadzenia,
                                    deviceInfo.new_Systemoperacyjny
                                }).ToList();

                List<DeviceRegistration> deviceRegistrations = new List<DeviceRegistration>();

                foreach (var item in devices)
                {
                    deviceRegistrations.Add(
                        new DeviceRegistration
                        {
                            DeviceId = item.new_Idurzadzenia,
                            Handle = item.new_Handle,
                            Platform = (DevicePlatform)item.new_Systemoperacyjny.Value
                        });
                }

                return deviceRegistrations;
            }
        }

        private enum StatusCode
        {
            Active = 1,
            Inactive = 100000000
        }
    }
}