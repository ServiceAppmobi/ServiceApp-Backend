using FluentNHibernate.Cfg.Db;
using log4net;
using Microsoft.AspNet.Identity;
using NHibernate;
using NHibernate.Context;
using Ninject;
using Ninject.Activation;
using RoyalApps.Common;
using RoyalApps.Data.SqlServer;
using RoyalApps.Models;
using RoyalApps.Repostories;
using RoyalApps.Web.Common;
using RoyalApps.Web.Common.Security;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;
using System.Web.Http;
using RoyalApps.Repositories;
using RoyalApps.Areas.API.Repostories;
using RoyalApps.Areas.api.Repositories.ProviderRepository;
using RoyalApps.Areas.api.Repositories.INotificationsRepository;
using RoyalApps.Areas.api.Adapters;
using System.Web.Http.ExceptionHandling;
using RoyalApps.Exceptions;
using RoyalApps.Areas.api.Repositories.PaymentRepository;
using FluentNHibernate.Cfg;
using NHibernate.Mapping;
using NHibernate.Tool.hbm2ddl;

namespace RoyalApps.App_Start
{
    public class NinjectConfiguration
    {
        public ISession newSession;
       
        /// <summary>
        /// Entry method used by caller to configure the given 
        /// container with all of this application's 
        /// dependencies. Also configures the container as this
        /// application's dependency resolver.
        /// </summary>
        public void Configure(IKernel container)
        {
            // Add all bindings/dependencies
            AddBindings(container);

            // Use the container and our NinjectDependencyResolver as
            // application's resolver
            //Dependency Resolver ma za zadanie stworzenie obiektu, którego framework   
            //wymaga w czasie wykonywania, włączając w te obiekty kontrolery (gdyż nie są one 
            //tworzone bezpośrednio). Dzięki Dependency Resolver można tworzyć instancje 
            //kontrolerów w imieniu frameworka. 
            var resolver = new NinjectDependencyResolver(container);
            GlobalConfiguration.Configuration.DependencyResolver = resolver;
            
        }

        /// <summary>
        /// Used to fetch the current thread's principal as 
        /// an <see cref="IUserSession"/> object.
        /// </summary>
        private IUserSession CreateUserSession(IContext arg)
        {
            var usersession = new UserSession(newSession);
            CurrentSessionContextAdapter.CurrentUserSession = usersession;
            return usersession;
        }

        /// <summary>
        /// Wstrzyjkujemy nasze zależności do kontenera (Wstrzykiwanie odbywa się poprzez konstruktor klasy obiektu np. IUserProfilesRepository).
        /// </summary>
        /// <param name="container"></param>
        private void AddBindings(IKernel container)
        {
            ConfigureNHibernate(container);
            container.Bind<IActionLogHelper>().To<ActionLogHelper>();
            container.Bind<IExceptionMessageFormatter>().To<ExceptionMessageFormatter>();
            container.Bind<IActionExceptionHandler>().To<ActionExceptionHandler>();
            container.Bind<IActionTransactionHelper>().To<ActionTransactionHelper>();
            ConfigureLog4net(container);

            //każemy kontenerowi naszej fabryki stworzyć powiązanie polegające na tym, że za każdym razem kiedy wyślemy do kontenera żądanie utworzenia obiektu wymagającego IItemRepository, wtedy 
            //automatycznie wykonane zostanie mapowanie wiązania i przekazanie obiektu ItemRepository.
            container.Bind<IDateTime>().To<DateTimeAdapter>();
            container.Bind<IMembershipInfoProvider>().To<MembershipAdapter>();
            container.Bind<IDatabaseValueParser>().To<DatabaseValueParser>();
            container.Bind<ISqlCommandFactory>().To<SqlCommandFactory>();
            container.Bind<IHomeRepository>().To<HomeRepository>();
            container.Bind<IBillsRepository>().To<BillsRepository>();
            container.Bind<ICommunityRepostiory>().To<CommunityRepository>();
            container.Bind<IRealEstatesRepository>().To<RealEstatesRepository>();
            container.Bind<ICorrespondenceRepository>().To<CorrespondenceRepository>();
            container.Bind<IDocumentsRepository>().To<DocumentsRepository>();
            container.Bind<IReportsRepository>().To<ReportsRepository>();
            container.Bind<ICheckPermissionManagerRepository>().To<CheckPermissionManagerRepository>();
            container.Bind<IFinancesRepository>().To<FinancesRepository>();
            container.Bind<IServicesRepository>().To<ServicesRepository>();
            container.Bind<IHomeApiRepository>().To<HomeApiRepository>();
            container.Bind<IFinanceApiRepository>().To<FinanceApiRepository>();
            container.Bind<IRealEstateApiRepository>().To<RealEstateApiRepository>();
            container.Bind<ICommunityApiRepository>().To<CommunityApiRepository>();
            container.Bind<IRegisterApiRepository>().To<RegisterApiRepository>();
            container.Bind<IServiceApiRepository>().To<ServiceApiRepository>();
            container.Bind<IProviderRepository>().To<ProviderRepository>();
            container.Bind<IClientApiRepository>().To<ClientApiRepository>();
            container.Bind<IAccountRepository>().To<AccountRepository>();
            container.Bind<INotificationsRepository>().To<NotificationsRepository>();
            container.Bind<IPushNotificationAdapter>().To<PushNotificationAdapter>();
            container.Bind<IExceptionHandler>().To<ErrorHandler>();
            container.Bind<IExceptionLogger>().To<AiExceptionLogger>();
            container.Bind<IPaymentRepository>().To<PaymentRepository>();

            //container.Bind<IJobFactory>().To<JobFactory>();
            //container.Bind<Func<Type, IJob>>().ToMethod(ctx => t => (IJob)ctx.Kernel.Get(t));
            //container.Bind<IScheduler>().To<Test>().InRequestScope();
            //container.Bind<ISchedulerFactory>().To<StdSchedulerFactory>();
            //container.Bind<JobManager>().ToSelf().InSingletonScope();

            //container.Bind<IDistContractsRepository>().To<DistContractsRepository>();
        }

        /// <summary>
        /// Konfiguracja Log4net
        /// </summary>
        /// <param name="container"></param>
        private void ConfigureLog4net(IKernel container)
        {
            log4net.Config.XmlConfigurator.Configure();
            var loggerForWebSite = LogManager.GetLogger("RoyalAppsWebsite");
            container.Bind<ILog>().ToConstant(loggerForWebSite);
        }

        /// <summary>
        /// Konfiguracja NHibernate
        /// </summary>
        /// <param name="container"></param>
        private void ConfigureNHibernate(IKernel container)
       {
            //<<< New Build the NHibernate ISessionFactory object Configuration >>>>
            var sessionFactory = FluentNHibernate.Cfg.Fluently.Configure().Database(
                  MsSqlConfiguration.MsSql2012.ConnectionString(c => c.FromConnectionStringWithKey("DefaultConnection")).ShowSql())
              .CurrentSessionContext("web")
              .Mappings(m => m.FluentMappings.AddFromAssemblyOf<SqlCommandFactory>()).BuildSessionFactory();
           
            // Add the ISessionFactory instance to the container
            container.Bind<ISessionFactory>().ToConstant(sessionFactory);

            // Configure a resolver method to be used for creating ISession objects
            container.Bind<ISession>().ToMethod(CreateSession);
            //container.Bind<IUserSession>().ToMethod(CreateUserSession).InRequestScope();
            container.Bind<ICurrentSessionContextAdapter>().To<CurrentSessionContextAdapter>();
        }


        public ISession CreateSession(IContext context)
        {
            var sessionFactory = context.Kernel.Get<ISessionFactory>();
            if (!CurrentSessionContext.HasBind(sessionFactory))
            {
                // Open new ISession and bind it to the current session context
                var session = sessionFactory.OpenSession();
                CurrentSessionContext.Bind(session);
            }
            
            newSession = sessionFactory.GetCurrentSession();
            CurrentSessionContextAdapter.CurrentSession = newSession;
            return sessionFactory.GetCurrentSession();
        }

      
    }
    
}