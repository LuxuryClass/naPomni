using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ApplicationModels;

namespace Reminders.Api.Infrastructure;

internal sealed class ApiRouteConvention : IControllerModelConvention
{
    private static readonly AttributeRouteModel Prefix = new(new RouteAttribute("api"));

    public void Apply(ControllerModel controller)
    {
        foreach (var selector in controller.Selectors)
            selector.AttributeRouteModel = AttributeRouteModel.CombineAttributeRouteModel(Prefix, selector.AttributeRouteModel);
    }
}
