Update 12.05.2018

#API for iZarzadca

## TFS

**Required to add TFs Tasks if they have not been added before and hooking Changesets to Workitems.**

## Documents

**Owner asks you to complete the documentation and the manager - API.docx**
* you must enter how the result will be formatted (what numeric fields, dates, strings, where nulle, where not)
* describe the input parameters
* errors description

Klasa proxy umozliwiająca komunikację z CRM jest w iZarzadca/Models/crm.cs - Mozna ją generować narzędziem CrmSvcUtil.exe
* documents [https://msdn.microsoft.com/pl-pl/library/gg695820%28v=crm.7%29.aspx?f=255&MSPPError=-2147217396]
* link [https://www.microsoft.com/en-us/download/details.aspx?id=50032]

The command to generate a proxy using CrmSvcUtil: 
CrmSvcUtil.exe /url:https://izarzadca.crm4.dynamics.com /username:pkarolak@manageronline.onmicrosoft.com /password:REPLACE_ON_SERVER /out:"crm.cs" /namespace:Xrm /servicecontextname:XrmServiceContext



Generator files with the appropriate configuration added to iZarzadca/RoyalApps/Models/Tools
wystarczy w ww katalogu uruchomić CrmSvcUtil.exe /url:https://izarzadca.crm4.dynamics.com i skopiować plik crm.cs do folderu nizej.



** NOTE - There are two versions of the documentation API**
1. iZarzadca - API.docx - which contains the tested methods currently used in the iOS application
2. 2016.07.24 Documents-iZarzadca.docx - made by the previous developer and contains a not very interesting list of methods with useless descriptions
### Projects
| Projekt                   |   Opis            
|---------------------------|--------------------------
| iZarzadca                 | Project Webserwice WWW i Api - Api need to be moved to iZarzadca.WebApi
| iZarzadca.Common          | 
| iZarzadca.Data            |
| iZarzadca.Data.SqlServer  |
| iZarzadca.DataAccess      | Data access layer for Api - from the setup is to be shared for the service and api
| iZarzadca.Web.Common      |
| iZarzadca.WebApi          | Pre-project WebApi with configured (basic) Swagger(Pak Swashbuckle)

### Metods

| Controller        |  Metoda                                  | metoda api                     |  Opis                      | Uwagi
|-------------------|------------------------------------------|--------------------------------|----------------------------|-------------------------------------------
| Account           |
| Authentication    |
| Community         |
| Dictionaries      |
| Finance           |
| Home              |
| Notifications     |
| RealEstate        |
| Register          |
| Service           |   GetServicePending                      | /Service/GetServicePending    | List of applications awaiting acceptance of the contractor - note [https://www.evernote.com/l/Af3sZeazNZNJKIVOI6A17-uy36yMoKjPfqU] |



## Customer request

 1. Adding a panel to reset the password
 
## Dictionary of concepts

| Polish                            |  English
|-----------------------------------|-------------------------------
| Zapytania Klienta (Usług)         | ServiceRequests (OrderRequests)

## test accounts (login by  /Token)

 * User: username=borowik password=REPLACE_ON_SERVER ( w crm:  marek corking )
 * Service Provider: username=qwerty12 password=REPLACE_ON_SERVER
 
## Access to Azure account

user: pawel.rytel@izarzadca.pl
pass: REPLACE_ON_SERVER (rotated; see password manager)

## Access to CRM 

user: biuro@izarzadca.pl
pass: REPLACE_ON_SERVER (rotated; see password manager)

SQL DB also used:
Server=sqlprod.izarzadca.pl
in the web.config file, To be able to log on DB from outside, you need to set and exception for AWS IP on Firewall 
