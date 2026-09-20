using Ninject;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Web.Http.Dependencies;



namespace RoyalApps.Web.Common
{
    /// <summary>
    ///  //Dependency Resolver ma za zadanie stworzenie obiektu, którego framework   
    //wymaga w czasie wykonywania, włączając w te obiekty kontrolery (gdyż nie są one 
    //tworzone bezpośrednio). Dzięki Dependency Resolver można tworzyć instancje 
    //kontrolerów w imieniu frameworka. 
    /// </summary>
    public class NinjectDependencyResolver : IDependencyResolver
    {
        private readonly IKernel _container;

        public IKernel Container
        {
            get { return _container; }
        }

        public NinjectDependencyResolver(IKernel container)
        {
            _container = container;
        }

        public object GetService(Type serviceType)
        {
            return _container.TryGet(serviceType);
        }

        public IEnumerable<object> GetServices(Type serviceType)
        {
            return _container.GetAll(serviceType);
        }

        public IDependencyScope BeginScope()
        {
            return this;
        }

        public void Dispose()
        {
            // noop
        }

    }
}
