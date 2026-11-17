// Reduced motion: keep the one-shot demo still and let the visitor start it.
const demo = document.querySelector(".hero-demo");
if (demo && matchMedia("(prefers-reduced-motion: reduce)").matches) {
  demo.autoplay = false;
  demo.pause();
  demo.currentTime = 0;
  demo.controls = true;
}
