// Three buttons under a scene, to look at it in a browser. The converter uses show() as well.
const svg = document.querySelector('svg'), STATES = ['wait', 'open', 'fail'];
svg.setAttribute('width', 640);
svg.style.display = 'block';

function show(state) {
  svg.removeAttribute('class');
  svg.getBoundingClientRect();                   // or the browser sees no change, and what has played does not play again
  svg.setAttribute('class', 's-' + state);
}

for (const state of STATES) {
  const button = document.body.appendChild(document.createElement('button'));
  button.textContent = state;
  button.onclick = () => show(state);
}
show('wait');
