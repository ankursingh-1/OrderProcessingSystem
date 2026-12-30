import { useState } from "react";
import Dashboard from "./pages/Dashboard";
import CreateOrder from "./pages/CreateOrder";
import Orders from "./pages/Orders";
import Inventory from "./pages/Inventory";
import Payments from "./pages/Payments";
import Shipments from "./pages/Shipments";
import EventLogs from "./pages/EventLogs";

function App() {
  const [page, setPage] = useState("Dashboard");

  const pages: Record<string, React.ReactNode> = {
    Dashboard: <Dashboard />,
    "Create Order": <CreateOrder />,
    Orders: <Orders />,
    Inventory: <Inventory />,
    Payments: <Payments />,
    Shipments: <Shipments />,
    "Event Logs": <EventLogs />,
  };

  return (
    <div className="container-fluid">
      <div className="row">
        <div className="col-md-2 bg-dark text-white min-vh-100 p-3">
          <h5>Order System</h5>
          <hr />

          {Object.keys(pages).map((item) => (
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

        <div className="col-md-10 p-4">
          <h3>{page}</h3>
          <hr />
          {pages[page]}
        </div>
      </div>
    </div>
  );
}

export default App;