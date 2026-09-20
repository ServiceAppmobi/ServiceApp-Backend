using RoyalApps.Models;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Web;

namespace RoyalApps.Models
{
    public class LeadFormModel
    {
        [Required]
        public string name { get; set; }
        [Required]
        public string surname { get; set; }            
        public string phone_1 { get; set; }
        [Required]
        public string phone_2 { get; set; }
        [Required]
        public string email { get; set; }
        public string street { get; set; }
        [Required]
        public string number { get; set; }
        [Required]
        public string city { get; set; }
        [Required]
        public string region { get; set; }
        [Required]            
        public string country { get; set; }
        [Required]            
        public string question_1 { get; set; }
        [Required]
        public string question_2 { get; set; }
        [Required]
        public string question_3 { get; set; }
        [Required]
        public string question_4 { get; set; }
        [Required]
        public string question_5 { get; set; }
    }
    
    public class ValidateAccountForm
    {
        public ValidateAccountForm(LeadFormModel accountFormModel)
        {   
            try 
	        {   
	            var validationContext = new ValidationContext(accountFormModel, null, null);
                var validationResult = new List<ValidationResult>();
                var isValid = Validator.TryValidateObject(accountFormModel, validationContext, validationResult);

                if (!isValid)
                    throw new Exception("Error: 00");
	        }
	        catch (Exception)
	        {
		
		        throw;
	        }
        }
    }
}