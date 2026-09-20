using System;

namespace RoyalApps.Areas.API.Models
{
    /// <summary>
    /// BaseOperationResult
    /// </summary>
    public class BaseOperationResult
    {
        private bool isSuccess;
        private ErrorMessage errorMessage; 

        /// <summary>
        /// IsSucces
        /// </summary>
        public bool IsSuccess
        {
            get { return isSuccess; }
        }

        /// <summary>
        /// ErrorMessage - null if success is true
        /// </summary>
        public ErrorMessage ErrorMessage
        {
            get { return errorMessage; }
        }

        /// <summary>
        /// BaseOperationResult
        /// </summary>
        /// <param name="isSuccess"></param>
        /// <param name="errorMessage"></param>
        public BaseOperationResult(bool isSuccess, ErrorMessage errorMessage = null)
        {
            if (isSuccess == false && errorMessage == null)
            {
                throw new ArgumentException();
            }

            this.isSuccess = isSuccess;
            this.errorMessage = errorMessage;
        }
    }
}