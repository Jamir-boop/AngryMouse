const pixelId = document.body.dataset.metaPixelId;

if (pixelId) {
  const choice = localStorage.getItem("angrymouse-meta-consent");
  if (choice === "allow") loadPixel();
  if (!choice) showConsent();
}

function showConsent() {
  const box = document.createElement("aside");
  box.className = "consent";
  box.setAttribute("aria-label", "Analytics consent");
  box.innerHTML = '<p>May we use Meta Pixel to measure whether our ads work?</p><div><button type="button">No thanks</button><button type="button">Allow</button></div>';
  const [deny, allow] = box.querySelectorAll("button");
  deny.addEventListener("click", () => save("deny", box));
  allow.addEventListener("click", () => { save("allow", box); loadPixel(); });
  document.body.append(box);
}

function save(choice, box) {
  localStorage.setItem("angrymouse-meta-consent", choice);
  box.remove();
}

function loadPixel() {
  if (document.querySelector('script[data-angrymouse-pixel]')) return;
  window.fbq = window.fbq || function () { (window.fbq.queue = window.fbq.queue || []).push(arguments); };
  window.fbq("init", pixelId);
  window.fbq("track", "PageView");
  const script = document.createElement("script");
  script.async = true;
  script.dataset.angrymousePixel = "true";
  script.src = "https://connect.facebook.net/en_US/fbevents.js";
  document.head.append(script);
}
