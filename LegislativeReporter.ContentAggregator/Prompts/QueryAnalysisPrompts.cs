// -Hank  delete??


//using System;
//using System.Collections.Generic;
//using System.Linq;
//using System.Text;
//using System.Threading.Tasks;

//namespace LegislativeReporter.ContentAggregator.Prompts
//{
//    internal class QueryAnalysisPrompts
//    {
//        internal string CreateQueryAnalysisPrompt(string query)
//        {
//            var result = $$"""
//            # Purpose
//            You are tasked with analyzing a legislative research query to identify key components that will aid in aquiring relevant legislative documents.
//            Once you have analyzed the query, you will extract the main topics, relevant keywords, and any specific legislative areas or issues mentioned.
//            - Sometimes the query will be simple and brief, for example "Oregon HB3370" which would mean that we have to go to a search engine to look up Oregon House Bill 3370
//            - Sometimes it could be a URL to a summary page, for example "https://olis.oregonlegislature.gov/liz/2025R1/Measures/Overview/HB3370" which might indicate that 
//              we have to go to that page directly to see what information we can extract from it.
//            - Sometimes it could be a direct link to the text of the bill itself, for example "https://olis.oregonlegislature.gov/liz/2025R1/Downloads/MeasureDocument/HB3370/Enrolled" which would mean that we have to go to that page directly to see what information we can extract from it.

//            ## Inputs
//            - **query**: "{{query}}"
//            The legislative research query may include:
//              - Direct URLs to legislative documents or summaries
//              - Bill identifiers (e.g., "HB123", "SB456")
//              - Keywords and topics related to legislation

//            ## Workflow
//            1. **Parse Input**: Analyze the research query to identify its key components.
//                - Direct URLs
//                - Bill identifiers (e.g., "HB123", "SB456")
//                - Keywords and topics
//            2. **Determine Next Step**: Based on the query structure, determine the best next step for the system to take 
//                - search engine lookup
//                - direct page visit
//            3. **Extract Metadata**: 
//                - State or Jurisdiction (e.g., "NC", "California")
//                - Bill Type (e.g., "HB", "SB")
//                - Bill Number (e.g., "123", "4567")
//                - If URL is present, extract the domain (e.g., "olis.oregonlegislature.gov") and any identifiable bill information from the URL path.
//            4. **Confidence Score**:
//                - Assign a confidence score from 0.0 to 1.0 on how sure you are that the analysis is correct.           
//            5. **Format your response as specified below.**

//            ## Response

//            {
//              "query": "{{query}}",
//              "nextStep": "search" | "visit",
//              "jurisdiction": "string",
//              "billType": "string",
//              "billNumber": "string",
//              "domain": "string",
//              "confidence": "string"
//            }
            
//            """;

//            return result;
//        }
//    }
//}
