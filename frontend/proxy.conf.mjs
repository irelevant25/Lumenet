// The development server hands what the page asks of the desk program (/api) and its hub (/hub) on to it.
//
// For /api it keeps its connection to the desk program open (an agent that keeps alive), and so the one to
// the page as well, instead of opening a new one for every ask: the page asks /api/alive every second, and
// without an agent the proxy closes both connections after each answer. Two new connections a second, each
// one through every filter of the PC, now and then failed (ERR_NO_BUFFER_SPACE and ERR_CONNECTION_REFUSED
// in the console of the page). See DEV.md, "The desk: how it is built".
import { Agent } from 'node:http';

const desk = 'http://localhost:5080';

export default {
  '/hub': { target: desk, ws: true },
  '/api': { target: desk, agent: new Agent({ keepAlive: true }) },
};
