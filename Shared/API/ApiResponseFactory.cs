using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Shared.API
{
    public static class ApiResponse
    {
        public static IResult Ok<T>(T data, string message = "Success")
        {
            return Results.Ok(new ApiResponse<T>
            {
                Success = true,
                Message = message,
                Data = data,
                Errors = null
            });
        }

        public static IResult Created<T>(T data, string message = "Created")
        {
            return Results.Created("", new ApiResponse<T>
            {
                Success = true,
                Message = message,
                Data = data,
                Errors = null
            });
        }

        public static IResult BadRequest<T>(List<string> errors, string message = "Bad Request")
        {
            return Results.BadRequest(new ApiResponse<T>
            {
                Success = false,
                Message = message,
                Data = default,
                Errors = errors
            });
        }

        public static IResult NotFound<T>(string message = "Not Found")
        {
            return Results.NotFound(new ApiResponse<T>
            {
                Success = false,
                Message = message,
                Data = default,
                Errors = new List<string> { message }
            });
        }

        public static IResult Unauthorized<T>(string message = "Unauthorized")
        {
            return Results.Unauthorized(new ApiResponse<T>
            {
                Success = false,
                Message = message,
                Data = default,
                Errors = new List<string> { message }
            });
        }

        public static IResult InternalError<T>(string message = "Internal Server Error")
        {
            return Results.StatusCode(500, new ApiResponse<T>
            {
                Success = false,
                Message = message,
                Data = default,
                Errors = new List<string> { message }
            });
        }
    }

}
