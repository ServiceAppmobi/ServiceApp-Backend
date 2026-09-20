using System;

namespace RoyalApps.Areas.API.Models
{
    /// <summary>
    /// OperationResult
    /// </summary>
    /// <typeparam name="T"></typeparam>
    public class OperationResult<T> : BaseOperationResult where T : class
    {
        private T content;

        /// <summary>
        /// Content
        /// </summary>
        public T Content {
            get { return content;  }
        }

        /// <summary>
        /// Parameterized constructor
        /// </summary>
        /// <param name="isSuccess"></param>
        /// <param name="errorMessage"></param>
        /// <param name="content"></param>
        public OperationResult(bool isSuccess, ErrorMessage errorMessage = null, T content = null) : base(isSuccess, errorMessage)
        {
            if (isSuccess == true && content == null)
            {
                throw new ArgumentException();
            }

            this.content = content;
        }
    }
}