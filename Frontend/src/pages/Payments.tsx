import { useEffect, useState } from "react";
import axios from "axios";

interface Order {
  id: string;
  customerName: string;
}

interface Payment {
  id: string;
  orderId: string;
  amount: number;
  status: string;
  transactionReference: string;
  createdAt: string;
}

function Payments() {
  const [payments, setPayments] = useState<Payment[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState("");

  const fetchPayments = async () => {
    try {
      setLoading(true);
      setError("");

      const orderResponse = await axios.get(
        "https://localhost:7159/api/Orders"
      );

      const orders: Order[] = orderResponse.data;

      const results = await Promise.all(
        orders.map(async (order) => {
          const response = await axios.get(
            `https://localhost:7128/api/Payment/order/${order.id}`
          );

          return response.data;
        })
      );

      setPayments(results.flat());
    } catch (err: unknown) {
      console.error("Payment API Error:", err);

      if (axios.isAxiosError(err)) {
        setError(
          err.response
            ? `API Error ${err.response.status}: ${JSON.stringify(err.response.data)}`
            : err.message
        );
      } else {
        setError("An unexpected error occurred.");
      }
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => {
    fetchPayments();
  }, []);

  return (
    <div className="card">
      <div className="card-header d-flex justify-content-between align-items-center">
        <h5 className="mb-0">Payment Transactions</h5>

        <button
          className="btn btn-primary btn-sm"
          onClick={fetchPayments}
          disabled={loading}
        >
          {loading ? "Loading..." : "Refresh"}
        </button>
      </div>

      <div className="card-body">
        {error && (
          <div className="alert alert-danger">{error}</div>
        )}

        {loading && <p>Loading payments...</p>}

        {!loading && !error && payments.length === 0 && (
          <div className="alert alert-info">
            No payment transactions found.
          </div>
        )}

        {!loading && payments.length > 0 && (
          <div className="table-responsive">
            <table className="table table-bordered table-striped align-middle">
              <thead className="table-light">
                <tr>
                  <th>Payment ID</th>
                  <th>Order ID</th>
                  <th>Amount</th>
                  <th>Transaction Reference</th>
                  <th>Status</th>
                  <th>Date</th>
                </tr>
              </thead>

              <tbody>
                {payments.map((payment) => (
                  <tr key={payment.id}>
                    <td>{payment.id}</td>
                    <td>{payment.orderId}</td>
                    <td>
                      ₹{payment.amount?.toLocaleString("en-IN")}
                    </td>
                    <td>{payment.transactionReference}</td>
                    <td>
                      <span
                        className={`badge ${
                          payment.status === "Successful"
                            ? "bg-success"
                            : payment.status === "Refunded"
                            ? "bg-warning text-dark"
                            : "bg-danger"
                        }`}
                      >
                        {payment.status}
                      </span>
                    </td>
                    <td>
                      {payment.createdAt
                        ? new Date(payment.createdAt).toLocaleDateString("en-IN")
                        : "-"}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </div>
    </div>
  );
}

export default Payments;