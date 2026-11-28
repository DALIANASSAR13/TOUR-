using AutoMapper;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TourGuide.BLL.DTOs.Payment;
using TourGuide.BLL.Services.Interfaces;
using TourGuide.DAL.Constants;
using TourGuide.PL.Extensions;
using TourGuide.PL.Services;
using TourGuide.PL.ViewModels;

namespace TourGuide.PL.Areas.Tourist.Controllers;

[Area("Tourist")]
[Authorize(Roles = Roles.Tourist)] // NFR-01
public class PaymentsController : Controller
{
    private readonly IPaymentService _payments;
    private readonly ICurrentUserService _currentUser;
    private readonly IMapper _mapper;

    public PaymentsController(IPaymentService payments, ICurrentUserService currentUser, IMapper mapper)
    {
        _payments = payments;
        _currentUser = currentUser;
        _mapper = mapper;
    }

    // GET /Tourist/Payments/Checkout/5
    [HttpGet]
    public async Task<IActionResult> Checkout(int id, CancellationToken ct)
    {
        if (_currentUser.UserId is not { } userId)
            return Challenge();

        var result = await _payments.GetCheckoutAsync(userId, id, ct);
        if (!result.Succeeded)
        {
            TempData["BookingError"] = result.Message;
            return RedirectToAction("Index", "Bookings");
        }

        var model = _mapper.Map<CheckoutViewModel>(result.Value);
        model.Pay.BookingId = id;
        return View(model);
    }

    // POST /Tourist/Payments/Pay
    [HttpPost]
    public async Task<IActionResult> Pay(PayViewModel model, CancellationToken ct)
    {
        if (_currentUser.UserId is not { } userId)
            return Challenge();

        if (ModelState.IsValid)
        {
            var result = await _payments.PayAsync(userId, _mapper.Map<PaymentRequest>(model), ct);
            if (result.Succeeded)
                return View("Receipt", _mapper.Map<PaymentReceiptViewModel>(result.Value));

            ModelState.AddResultErrors(result);
        }

        var checkout = await _payments.GetCheckoutAsync(userId, model.BookingId, ct);
        if (!checkout.Succeeded)
        {
            TempData["BookingError"] = checkout.Message;
            return RedirectToAction("Index", "Bookings");
        }

        var page = _mapper.Map<CheckoutViewModel>(checkout.Value);
        page.Pay = model;
        return View("Checkout", page);
    }
}