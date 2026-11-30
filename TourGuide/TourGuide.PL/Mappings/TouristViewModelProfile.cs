using AutoMapper;
using TourGuide.BLL.DTOs.Booking;
using TourGuide.BLL.DTOs.Payment;
using TourGuide.BLL.DTOs.Review;
using TourGuide.PL.ViewModels;

namespace TourGuide.PL.Mappings;

// Tourist area: DTOs <-> ViewModels.
public class TouristViewModelProfile : Profile
{
    public TouristViewModelProfile()
    {
        CreateMap<BookingDto, BookingItemViewModel>();

        // FR-12 price preview
        CreateMap<CreateBookingViewModel, CreateBookingRequest>();
        CreateMap<PriceQuoteDto, PriceQuoteViewModel>();

        // FR-14 checkout and payment
        CreateMap<CheckoutDto, CheckoutViewModel>(MemberList.Source);
        CreateMap<PayViewModel, CardDetails>();
        CreateMap<PayViewModel, PaymentRequest>()
            .ForMember(d => d.Card, o => o.MapFrom(s => s));
        CreateMap<PaymentReceiptDto, PaymentReceiptViewModel>();

        // FR-19 review form
        CreateMap<CreateReviewViewModel, CreateReviewRequest>();
    }
}