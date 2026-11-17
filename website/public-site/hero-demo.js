// Reduced motion: show the poster instead of the one-shot demo and let the visitor start it.
const demo = document.querySelector(".hero-demo");
if (demo && matchMedia("(prefers-reduced-motion: reduce)").matches) {
  demo.autoplay = false;
  demo.controls = true;
  demo.load(); // resets to the poster if autoplay already started
}
