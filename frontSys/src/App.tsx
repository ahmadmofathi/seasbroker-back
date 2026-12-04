import { BrowserRouter, Routes, Route } from 'react-router';
import ScrollToTop from './component/Home/ScrollToTop';
import { AdminAuthProvider } from './context/AdminAuthContext';
import { AlertProvider } from './context/AlertContext';
import { AdminNotificationProvider } from './context/AdminNotificationContext';

import Navbar from './component/Common/Navbar/Navbar';
import Footer from './component/Common/Footer';
import CopyRight from './component/Common/CopyRight';
import Chat from './component/App/Chat';

import Home from './page/Home';
import About from './page/About';
import Service from './page/Service';
import ServiceDetails from './page/ServiceDetails';
import OurTeamArea from './page/OurTeam';
import Testimonials from './page/Testimonial';
import Faqs from './page/Faqs';
import TrackShipmentView from './page/TrackShipmentView';
import EditRequest from './page/EditRequest';
import PrivacyPolicy from './page/PrivacyPolicy';
import TermsCondition from './page/TermsCondition';
import Error from './page/Error';
import Contact from './page/Contact';
import RequestQuote from './page/RequestQuote';
import TrackShipmentForm from './page/TrackShipmentForm';
import RequestClearance from './page/RequestClearance';
import ClearanceOffice from './page/ClearanceOffices';
import RequestRoute from './page/RequestRoute';
import ShipRoutes from './page/ShipRoutes';
import Register from './page/Register';
import ForgotPassword from './page/ForgotPassword';
import ResetPassword from './page/ResetPassword';

import ProtectedAdminRoute from './component/admin/ProtectedAdminRoute';
import AdminLayout from './page/admin/AdminLayout';
import AdminLogin from './page/admin/AdminLogin';
import AdminDashboard from './page/admin/AdminDashboard';
import AdminChats from './page/admin/AdminChats';
import AdminQuotes from './page/admin/AdminQuotes';
import AdminCargo from './page/admin/AdminCargo';
import AdminVessels from './page/admin/AdminVessels';
import AdminMatching from './page/admin/AdminMatching';
import AdminFormBuilder from './page/admin/AdminFormBuilder';
import AdminNotifications from './page/admin/AdminNotifications';
import AdminSettings from './page/admin/AdminSettings';
import AdminFaqs from './page/admin/AdminFaqs';
import AdminServices from './page/admin/AdminServices';
import AdminApiTest from './page/admin/AdminApiTest';
import AdminCharter from './page/admin/AdminCharter';

import { CharterAuthProvider } from './context/CharterAuthContext';
import CharterLayout from './component/Charter/CharterLayout';
import RequireRole from './component/Charter/RequireRole';
import CharterHome from './page/charter/CharterHome';
import CharterVessels from './page/charter/CharterVessels';
import CharterVesselDetail from './page/charter/CharterVesselDetail';
import CharterCompanies from './page/charter/CharterCompanies';
import CharterAuth from './page/charter/CharterAuth';
import CharterRequestNew from './page/charter/CharterRequestNew';
import CharterMyRequests from './page/charter/CharterMyRequests';
import CharterRequestDetail from './page/charter/CharterRequestDetail';
import CharterBookingDetail from './page/charter/CharterBookingDetail';
import CharterCompany from './page/charter/CharterCompany';

const PublicLayout: React.FC = () => (
  <ScrollToTop>
    <Navbar />
    <Routes>
      <Route path='/' element={<Home />} />
      <Route path='/about' element={<About />} />
      <Route path='/service' element={<Service />} />
      <Route path='/service_details' element={<ServiceDetails />} />
      <Route path='/our_team' element={<OurTeamArea />} />
      <Route path='/testimonials' element={<Testimonials />} />
      <Route path='/faqs' element={<Faqs />} />
      <Route path='/track_ship' element={<TrackShipmentForm />} />
      <Route path='/request_quote' element={<RequestQuote />} />
      <Route path='/privacyPolicy' element={<PrivacyPolicy />} />
      <Route path='/terms' element={<TermsCondition />} />
      <Route path='/contact' element={<Contact />} />
      <Route path='/your_shipment' element={<TrackShipmentView />} />
      <Route path='/edit_request' element={<EditRequest />} />
      <Route path='/clearance_offices' element={<ClearanceOffice />} />
      <Route path='/request_route' element={<RequestRoute />} />
      <Route path='/request_clearance' element={<RequestClearance />} />
      <Route path='/ship_routes' element={<ShipRoutes />} />
      <Route path='/register' element={<Register />} />
      <Route path='/forgot-password' element={<ForgotPassword />} />
      <Route path='/reset-password' element={<ResetPassword />} />
      <Route element={<Error />} />
    </Routes>
    <Footer />
    <CopyRight />
    <Chat />
  </ScrollToTop>
);

const CharterRoutes: React.FC = () => (
  <CharterAuthProvider>
    <Routes>
      <Route element={<CharterLayout />}>
        <Route index element={<CharterHome />} />
        <Route path="companies" element={<CharterCompanies />} />
        <Route path="vessels" element={<CharterVessels />} />
        <Route path="vessels/:id" element={<CharterVesselDetail />} />
        <Route path="signin" element={<CharterAuth mode="signin" />} />
        <Route path="signup" element={<CharterAuth mode="signup" />} />
        <Route path="request/new" element={<CharterRequestNew />} />
        <Route element={<RequireRole role="Client" />}>
          <Route path="my-requests" element={<CharterMyRequests />} />
          <Route path="requests/:id" element={<CharterRequestDetail />} />
          <Route path="bookings/:id" element={<CharterBookingDetail as="client" />} />
        </Route>
        <Route element={<RequireRole role="Company" />}>
          <Route path="company" element={<CharterCompany />} />
          <Route path="company/vessels/:id" element={<CharterVesselDetail as="company" />} />
          <Route path="company/bookings/:id" element={<CharterBookingDetail as="company" />} />
        </Route>
      </Route>
    </Routes>
  </CharterAuthProvider>
);

const AdminRoutes: React.FC = () => (
  <AdminAuthProvider>
    <AdminNotificationProvider>
      <Routes>
        <Route path="login" element={<AdminLogin />} />
        <Route element={<ProtectedAdminRoute />}>
          <Route element={<AdminLayout />}>
            <Route index element={<AdminDashboard />} />
            <Route path="quotes" element={<AdminQuotes />} />
            <Route path="chats" element={<AdminChats />} />
            <Route path="cargo" element={<AdminCargo />} />
            <Route path="vessels" element={<AdminVessels />} />
            <Route path="matching" element={<AdminMatching />} />
            <Route path="form-builder" element={<AdminFormBuilder />} />
            <Route path="notifications" element={<AdminNotifications />} />
            <Route path="settings" element={<AdminSettings />} />
            <Route path="faqs" element={<AdminFaqs />} />
            <Route path="services" element={<AdminServices />} />
            <Route path="charter" element={<AdminCharter />} />
            <Route path="api-test" element={<AdminApiTest />} />
          </Route>
        </Route>
      </Routes>
    </AdminNotificationProvider>
  </AdminAuthProvider>
);

const App: React.FC = () => {
  return (
    <AlertProvider>
      <BrowserRouter>
        <Routes>
          <Route path="/admin/*" element={<AdminRoutes />} />
          <Route path="/charter/*" element={<CharterRoutes />} />
          <Route path="/*" element={<PublicLayout />} />
        </Routes>
      </BrowserRouter>
    </AlertProvider>
  );
};

export default App;
