import { useState, type ReactNode } from "react";

import Dashboard from "./pages/Dashboard";
import CreateOrder from "./pages/CreateOrder";
import Orders from "./pages/Orders";
import Inventory from "./pages/Inventory";
import Payments from "./pages/Payments";
import Shipments from "./pages/Shipments";
import EventLogs from "./pages/EventLogs";

function App() {
  const [page, setPage] = useState("Dashboard");

  const pages: Record<string, ReactNode> = {
    Dashboard: <Dashboard />,
    "Create Order": <CreateOrder />,
    Orders: <Orders />,
    Inventory: <Inventory />,
    Payments: <Payments />,
    Shipments: <Shipments />,
    "Event Logs": <EventLogs />,
  };

  const menuItems = Object.keys(pages);

  return (
    <div className="container-fluid">
      <div className="row">

        {/* Sidebar */}
        <div className="col-md-2 bg-dark text-white min-vh-100 p-3">
          <h5>Order Processing</h5>
          <hr />

          {menuItems.map((item) => (
            <button
              key={item}
              className={`btn w-100 text-start mb-2 ${
                page === item ? "btn-primary" : "btn-dark"
              }`}
              onClick={() => setPage(item)}
            >
              {item}
            </button>
          ))}
        </div>

        {/* Main Content */}
        <div className="col-md-10 p-4">

          <div className="d-flex justify-content-between align-items-center">
            <h3>{page}</h3>
            <span className="badge bg-success">Order System</span>
          </div>

          <hr />

          <div>
            {pages[page]}
          </div>

        </div>
      </div>
    </div>
  );
}

export default App;