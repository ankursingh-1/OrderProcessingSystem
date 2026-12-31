import { useEffect, useState } from "react";
import api from "../services/api";

interface Order {
  id: string;
  customerName: string;
  totalAmount: number;
  status: number | string;
  createdAt: string;
}

function Dashboard() {
  const [orders, setOrders] = useState<Order[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState("");

  const fetchDashboard = async () => {
    try {
      setLoading(true);
      setError("");

      const response = await api.get("/Orders");
      setOrders(response.data);
    } catch (err) {
      console.error("Dashboard API Error:", err);
      setError("Unable to load dashboard statistics.");
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => {
    fetchDashboard();
  }, []);

  const getStatus = (status: number | string): string => {
    if (typeof status === "number") {
      const statuses = [
        "Pending",
        "InventoryReserved",
        "PaymentProcessing",
        "Confirmed",
        "Cancelled",
        "Failed"
      ];

      return statuses[status] ?? "Unknown";
    }

    return status;
  };

  const totalOrders = orders.length;

  const pendingOrders = orders.filter(
    order => getStatus(order.status) === "Pending"
  ).length;

  const completedOrders = orders.filter(
    order => getStatus(order.status) === "Confirmed"
  ).length;

  const failedOrders = orders.filter(
    order => {
      const status = getStatus(order.status);
      return status === "Failed" || status === "Cancelled";
    }
  ).length;

  const totalRevenue = orders.reduce(
    (total, order) => total + (order.totalAmount || 0),
    0
  );

  const cards = [
    { title: "Total Orders", value: totalOrders },
    { title: "Pending Orders", value: pendingOrders },
    { title: "Completed Orders", value: completedOrders },
    { title: "Failed Orders", value: failedOrders }
  ];

  return (
    <div>
      <div className="d-flex justify-content-between align-items-center">
        <h4>Order Processing Dashboard</h4>

        <button
          className="btn btn-primary btn-sm"
          onClick={fetchDashboard}
          disabled={loading}
        >
          Refresh
        </button>
      </div>

      {loading && <p className="mt-3">Loading dashboard...</p>}

      {error && (
        <div className="alert alert-danger mt-3">{error}</div>
      )}

      {!loading && !error && (
        <>
          <div className="row mt-4">
            {cards.map(card => (
              <div className="col-md-3 mb-3" key={card.title}>
                <div className="card p-3 shadow-sm">
                  <h6>{card.title}</h6>
                  <h3>{card.value}</h3>
                </div>
              </div>
            ))}
          </div>

          <div className="card p-4 mt-3 shadow-sm">
            <h5>Order Summary</h5>

            <div className="mt-3">
              <p>
                <strong>Total Revenue:</strong>{" "}
                ₹{totalRevenue.toLocaleString("en-IN")}
              </p>

              <p>
                <strong>Total Orders:</strong> {totalOrders}
              </p>
            </div>
          </div>
        </>
      )}
    </div>
  );
}

export default Dashboard;