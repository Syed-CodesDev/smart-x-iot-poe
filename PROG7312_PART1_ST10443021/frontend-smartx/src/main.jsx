import ReactDOM from "react-dom/client";
import { BrowserRouter } from "react-router-dom";
import App from "./App.jsx";
import "./styles.css";

// BrowserRouter gives every pillar a real URL (/ingestion, /command-stream),
// so the back button, deep links and refresh all work (React Router, 2026).
ReactDOM.createRoot(document.getElementById("root")).render(
    <BrowserRouter>
        <App />
    </BrowserRouter>,
);
