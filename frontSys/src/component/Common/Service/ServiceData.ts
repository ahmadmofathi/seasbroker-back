import img1 from '../../../assets/img/service/serv-1.jpg'
import img2 from '../../../assets/img/service/cropped-serv-2.jpg'
import img3 from '../../../assets/img/service/cropped-serv-5.jpg'
import img4 from '../../../assets/img/service/serv-3.jpg'

export interface ServiceItem {
  img: string;
  heading: string;
  para: string;
  button: string;
  link: string;
  /** A plain-language sentence shown on the single registration page. */
  detail: string;
}

export const ServiceData: ServiceItem[] = [
  {
    img: img1,
    heading: "Cargo Brokerage",
    para: "We facilitate the delivering of cargos, ensuring smooth transactions and timely deliveries.",
    button: "Register Cargo",
    link: "/request_quote",
    detail:
      "Tell us what you're shipping, where it starts and where it's going — we'll match it with the right vessel and get back to you with a quote.",
  },
  {
    img: img2,
    heading: "Ship Brokerage",
    para: "Our ship brokerage services connect you with reliable vessels and shipping partners for efficient transport.",
    button: "Register Ship Route",
    link: "/request_route",
    detail:
      "Have a vessel or a route to offer? Register the ship and its route so we can match it with cargo that fits.",
  },
  {
    img: img3,
    heading: "Customs Clearance",
    para: "Our customs clearance experts navigate the complexities of regulations to ensure your cargo moves seamlessly.",
    button: "Register Clearance",
    link: "/request_clearance",
    detail:
      "Need customs clearance? Share your shipment details and our clearance team will take care of the paperwork.",
  },
  {
    img: img4,
    heading: "Vessel Chartering",
    para: "Charter supply boats and tugboats from approved owners. Get ranked matches, compare quotations and book online.",
    button: "Charter a Vessel",
    link: "/charter",
    detail:
      "Looking to charter a supply boat or tugboat? Browse approved vessels, compare quotations and book online.",
  },
];
