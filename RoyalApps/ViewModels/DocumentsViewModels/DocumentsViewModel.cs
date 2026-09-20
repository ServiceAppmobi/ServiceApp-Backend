using RoyalApps.Repostories;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;
using Xrm;

namespace RoyalApps.ViewModels.DocumentsViewModel
{

    public class DocumentsViewModel
    {
        public DocumentsViewModel(IDocumentsRepository documentsRepository)
        {

        }

        public IList<new_ogoszenia> Ads { get; set; }
        public IList<new_ogoszenia> Votings { get; set; }
        public IList<new_ogoszenia> Certificates { get; set; }
        public IList<new_ogoszenia> Acts { get; set; }
        public IList<Account> Community { get; set; }
        public new_ogoszenia AdDetails { get; set; }
        public PagedList.IPagedList<Xrm.new_ogoszenia> DocumentList { get; set; }
    }
}