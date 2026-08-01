using System;
using System.Linq;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace WebQuanAo.Filters
{
    public class CustomAuthorizeAttribute : TypeFilterAttribute
    {
        public CustomAuthorizeAttribute(params string[] roles) : base(typeof(CustomAuthorizeFilter))
        {
            Arguments = new object[] { roles };
        }
    }

    public class CustomAuthorizeFilter : IAuthorizationFilter
    {
        private readonly string[] _roles;

        public CustomAuthorizeFilter(string[] roles)
        {
            _roles = roles;
        }

        public void OnAuthorization(AuthorizationFilterContext context)
        {
            var session = context.HttpContext.Session;
            var userId = session.GetInt32("UserId");
            var role = session.GetString("UserRole");

            // Chưa đăng nhập
            if (userId == null || string.IsNullOrEmpty(role))
            {
                context.Result = new RedirectToActionResult("Login", "Account", null);
                return;
            }

            // Bỏ qua filter cấp Controller nếu có filter cấp Action chi tiết hơn
            var filters = context.Filters;
            var myIndex = filters.IndexOf(this);
            if (myIndex >= 0)
            {
                var hasActionLevel = filters.Skip(myIndex + 1).Any(f => f is CustomAuthorizeFilter);
                if (hasActionLevel)
                {
                    return;
                }
            }

            // Kiểm tra phân quyền cụ thể
            if (_roles.Length > 0 && !_roles.Contains(role))
            {
                // Không có quyền truy cập
                context.Result = new RedirectToActionResult("AccessDenied", "Account", null);
            }
        }
    }
}
